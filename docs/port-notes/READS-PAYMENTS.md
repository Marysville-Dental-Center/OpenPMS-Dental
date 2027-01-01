# READS-PAYMENTS: payments, payment plans, adjustments, repeating charges and cards, what an answer must carry

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Before the windows opened from the Account (piece RD-6 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure)) are built: what Edit Payment, the income transfer, the payment plans, the adjustments, the repeating and recurring charges and the card windows read today, what one answer has to bring in its place, and what is missing in the specification.
The windows are built since ("The plan of the build" and the pieces below it), and all of it came with version 1.0. Until then `ApiRouting.AreasReadInThisBuild` was empty and the database was read.

**Compared:** the program at `132de6c95` with OpenPMS-Dental-API's specification of 2026-12-27. By reading only: the service's code was not read, and nothing was run or measured. The Account and the insurance payments are in [READS-RD6](READS-RD6.md). The saves, their checks and the rules of the amounts are in [api-ledger.md](../specs/api-ledger.md) (3.19 is the rule of what is owed) and are not repeated.

FP is `Forms/FormPayment.cs`, FSE `Forms/FormPaySplitEdit.cs`, FPS `Forms/FormProcSelect.cs`, FIT `Forms/FormIncomeTransferManage.cs`, FPP `Forms/FormPayPlan.cs`, FPD `Forms/FormPayPlanDynamic.cs`, FA `Forms/FormAdjust.cs`, FAM `Forms/FormAdjMulti.cs`, FCE `Forms/FormCreditCardEdit.cs`, FRH `Forms/FormRecurringChargesHistory.cs`, FCT `Forms/FormCardTransactions.cs`, PE `Db Multi Table/PaymentEdit.cs`, PPE `Db Multi Table/PayPlanEdit.cs`, PP `Data Interface/PayPlans.cs`, XW `Data Interface/XWebResponses.cs`.

**In short.** The saves are the API's already, and two windows read through it: Recurring Charges and Card Transactions. `getPaymentWhole` and `getPayPlanWhole` bring the stored rows with one `ETag`, but not what stands around them. What is missing is one thing in many places: **the account's charges with what is left on each.** Edit Payment, the income transfer, a payment plan's production, its credits, Add Multiple Adjustments and Select Procedure each read the family's whole history for it, and two of them work it out by a second rule.
**One new answer serves six windows** (`getAccountCharges`), four are new beside it, two are extended. Two windows write when they are opened. Two faults let staff see a wrong amount or lose a setting (YB1, YB2).

**Rights:** `AccountModule` for every read here, as the specification has it; what a user may change is said by the save, and by `Allowed` in the answer where a window greys its buttons. **Clinics:** a payment, a plan or a card is opened from its patient, whoever's clinic it is of. The lists of the whole practice (part 5) follow the rule of the other lists: `ClinicNum` left out means all of the user's clinics.

## The plan of the build

Every piece is switched off (area `Ledger`), leaves the way through the database as it is, and has tests that open the window both ways and compare what it shows. A window opened from the Account reads for itself: the Account's own answer is [READS-RD6](READS-RD6.md).

| Piece | Windows | Answers |
|---|---|---|
| P1 | Edit Adjustment, wherever it is opened; Select Adjustment of Edit Procedure; the change of many repeating charges | `getAdjustmentEdit`, `getNewAdjustmentEdit`, `listAdjustments` with `Unattached`, `updateRepeatChargeAmounts` with `PreviewOnly` |
| P2 | The practice's lists: Recurring Charges and its history, Card Transactions, the portal's payments, Online Payments, the comparison with X-Charge, CareCredit Transactions, the invoice of a super family | those of part 5 below |
| P3 | A patient's saved cards: Credit Card Manage, Edit Credit Card, and the question about approved cards that are on no payment | `listCreditCards`, `listOpenCardApprovals` |
| P4 | What is owed: the charges and credits of an answer as the entries that the program's own code works on (`AccountEntry`). With it Select Procedure, Add Multiple Adjustments and the Income Transfer Manager | `getAccountCharges` |
| P5 | Payment plans: old, of insurance, dynamic; Add Production, Tx Credits, Select Payment Plan | `getPayPlanEdit`, `getNewPayPlanEdit`, `listPayPlanFigures`, `getAccountCharges` |
| P6 | Edit Payment, Edit Payment Split, Select Adjustment of a split | `getPaymentEdit`, `getNewPaymentEdit`, and the entries of P4 |
| P7 | Voids and refunds of X-Web, PaySimple and Global Payments V2, where the server sends them: from Edit Payment, the payment of an insurance claim and Card Transactions | `startCardTransaction` with `CanRun`, `runCardTransaction`, `getCardTransaction` |

**Why in this order.** P1 to P3 need no rule of what is owed; they settle how a dialog of money asks, waits, saves and says that something has changed. P4 is the part that P5 and P6 stand on, and is proved first on three small windows. Edit Payment is the largest and the one that the front desk has open all day, so it comes last.

**Shared, built once:** the answer's rows and entries (P4), one class for a dialog of the ledger (question, waiting, "has changed", saves in its scope; P1). The Account's saves name its screen as READS-RD6 has it: a dialog that closes after its save asks nothing more.

**Missing in the specification:** nothing that a piece waits for. Open is the shorter answer without settled charges (Y1); it is measured with P4.

### P1, built

Switched off, with [AdjustmentReadTests](../../tests/OpenPmsApiTests/AdjustmentReadTests.cs) and [AdjustmentEditTests](../../tests/OpenPmsApiTests/AdjustmentEditTests.cs): each window is opened both ways and compared, Edit Adjustment also by its picture.

- **Edit Adjustment** is one question, `getAdjustmentEdit` or `getNewAdjustmentEdit`. The window opens at once and is covered until the answer is in it; without one it says why, keeps asking and fills by itself. One that was deleted is said, and the window closes. The fields are filled by the same code as from the database.
- **Another procedure** asks once more, with `ProcNum`; the window is covered until its figures are there. Nothing that is typed changes.
- **A payment or an adjustment that another computer enters** changes the figures of the procedure and what may be done with the adjustment.
- **The save** takes `RowETag` and reads nothing before. When that version is no longer the stored one, the adjustment is read: if none of its columns differs, it is saved, else the window says that somebody changed it.
- **Select Adjustment** (Edit Procedure) is `listAdjustments` with `Unattached`, put in the order of date and number.
- **Edit Multiple Repeating Charges** looks for the charges with `PreviewOnly`, off the window's thread, and takes the patients' names for its file from there. A wrong number of a super family is refused by the API.
- **Shared:** `ApiDialog` is the class for a dialog of the ledger (cover, reason, later answers, saves in its scope).
- **After Attach,** whether the procedure is of an ortho case comes with the answer of Select Procedure.
- **Different from the database:** an adjustment opened from an older list is shown as it is stored now. One on a dynamic payment plan that is made negative is refused by the API when it is saved, after the window's own questions; from the database
  the window refuses it first.
- **A bug corrected in both ways:** the figures of a procedure that is gone were those of all payments that belong to no procedure. They are empty now.

### P2, built

Switched off, with [LedgerListsTests](../../tests/OpenPmsApiTests/LedgerListsTests.cs) and [RecurringHistoryReadTests](../../tests/OpenPmsApiTests/RecurringHistoryReadTests.cs). `LedgerLists` has the questions and makes the answers into the rows that the windows' own code works with.

- **Recurring Charges History, Online Payments and the three lists of CareCredit Transactions** are read in the background with `ApiListWindow`, as the lists of the Appointments: covered while the answer is on its way, a word when there is none, and in the title that something changed. All pages of an answer are read, each row once. What is chosen within the days that are there is looked at here and asks nothing.
- **A row of these lists is no whole row** and is never saved. Online Payments reads the payment when it is opened; the other windows save by number.
- **The entries for an invoice of a super family** come in the background, in the columns that the Account takes them back in.
- **Card Transactions** takes the names, the payments and the adjustments from the answer, and the portal's payments from `listPortalPayments`. It still waits for the API when it reads, as before this piece.
- **X-Charge Reconcile** asks for one part of `listXChargeDifferences` for each button.
- **Recurring Charges** takes the names from the list of what is due.
- **Finance Charges, Late Charges and Charges Not Finished:** the names of the patients whose charge an undo left come with `getBillingChargeRun`; those of the other rows of Charges Not Finished with `listPatients`, one call for each 500.
  Patients that the user may not see are counted, not named, and the first 500 have a name; from the database all are named.
- **A payment that is opened from a list** is read then, by its number (`LedgerL.OpenPayment`): the payment, its patient and the family. So are the payments and patients of an unfinished save or of an answer that only this computer has, in Card Transactions.
- **Patient Portal Transactions** is not changed: with the ledger saved through the API it is not in the menu, and Card Transactions has its rows.
- **Missing in the specification:** the payments of the saves in `listLedgerSaves`.

### P3, built

Switched off, with [LedgerListsTests.Cards](../../tests/OpenPmsApiTests/LedgerListsTests.Cards.cs). `SavedCards` is the one answer (`listCreditCards` with `WithPayPlans`) of both windows.

- **Credit Card Manage** is read in the background with `ApiListWindow`. Which card company has a token for a card is what the API says of it. The cards of the portal's web page stay out of the window; they are in the answer, so Up and Down ask nothing.
- **Edit Credit Card** opened from the list has the list's answer and asks nothing. Opened by itself it asks once, and is covered until the answer is there.
- **After a save** the list comes in the save's answer. The new card is selected, else the same one, and the first when the card was deleted.
- **The present payment plan** of a card is always in the box, closed or not (YB1).
- **A token** comes from the API only with the start of a card transaction (P10). Nobody here needs it for a change or a deletion (P10).
- **Approved cards that are on no payment** were read from `listOpenCardApprovals` already, before a card is run. The payment that may be such an approval is named by its day and amount from `listPayments`; when it does not come, the question is asked without them. The Settle window opened from that question takes its names from the API too.
- **Still read from the database:** nothing, with the saves through the API too (P10).
- **Missing in the specification:** nothing.

### P4, built

Switched off, with [LedgerListsTests.Charges](../../tests/OpenPmsApiTests/LedgerListsTests.Charges.cs). `AccountChargeRows` makes one answer of `getAccountCharges` into the entries (`AccountEntry`) that the program's windows work with. What is left on a charge is the API's figure.

- **The splits of the screen** are the window's to add, since nothing has stored them. The payment is asked for with `ExceptPayNum`; then the program's own code puts each split on what it is attached to, and what is left of them, with the credits that still have something, on the open charges (`PaymentEdit.LinkSplitsOfScreen`). Edit Payment (P6) uses the same.
- **Select Procedure** has the one rule of the account now for money that is on nothing (Y2). What is left on one procedure is as before: the estimates of insurance and write-off are taken off a planned one, which the account counts whole, and one that was paid too much is listed below 0. A payment that stands on the procedure under another provider or clinic pays it too, while the account keeps it beside the procedure until an income transfer. So the breakdown under the list adds up. A split that was taken away on the screen no longer counts (YB3), and an old plan that somebody else pays does (YB2). The three ways to count credits are looked at in the same answer and ask nothing.
- **Add Multiple Adjustments** is covered until the answer is there. Where the practice sends accounts to the collection agency, `getNewAdjustmentEdit` says whether the family is with it. What is changed elsewhere meanwhile comes into the grid; what was added here, and what is chosen, stays.
- **Income Transfer Manager** sends its save of the claim payments by total as it opens, in the background, and the save's answer brings the charges (`ApiFirstSave`); beside it, it asks for the transfers. So nothing waits for the save, and the charges cost no call of their own. A transfer that the save had to make as a payment has the transfers asked for again. When the save is refused, the window says why and shows the account as it is; it stayed empty before. The transfers follow the events of the family's payments, and are asked for again after a save. Whether a button has anything to do is what the API says; with a reason why no transfer can be made the button stays on and says it.
- **Whether a chosen procedure is of an ortho case** is in the answer.
- **Claim payments by total that nobody has transferred** (`ClaimPaysAsTotal`) are among the charges, as today: only a user without the right to make a payment sees them. The save as the window opens is sent also when there are none, since it does more than the transfer.

### P5, built

Switched off, with [LedgerListsTests.Plans](../../tests/OpenPmsApiTests/LedgerListsTests.Plans.cs) [LedgerListsTests.PlansDynamic](../../tests/OpenPmsApiTests/LedgerListsTests.PlansDynamic.cs) and [PayPlanReadTests](../../tests/OpenPmsApiTests/PayPlanReadTests.cs), which compares the pictures too. `PayPlanEditData` is the one answer (`getPayPlanEdit` or `getNewPayPlanEdit`) of the plan's windows.

- **The older plan, the plan of insurance and the dynamic plan** are each one question, covered until the answer is there. A save takes the version that is shown and reads nothing before. Save and Delete close the window and ask nothing more; after any other save the plan is read again.
- **A later answer** brings what others did, for example a payment. Terms that are typed and production that is chosen but not saved stay as they are.
- **After its own save** the window knows its new production by the numbers in the save's answer, so that the next save goes also when the plan could not be read again in between.
- **The schedule of a dynamic plan** is the API's for the stored terms. For terms that are not saved the program works it out itself, with its own code and only from the answer (`PayPlanFacts`): it asks nothing while someone types.
- **Charges that are due** are issued by the API when the plan is opened. When that is not possible, staff are told why and the plan opens with the charges it has.
- **Select Production** is `getAccountCharges` with `Unattached`, without what the window already has. **Tx Credits** works on the entries of P4. **Select Payment Plan** is `listPayPlanFigures`.
- **Opened from the Account** a plan is not looked up first: the account knows its kind, and the window says when the plan is gone.
- **A bug corrected in both ways:** Tx Credits refused a procedure on a dynamic plan only when that plan had a charge for it. One on a dynamic plan that has charged nothing yet is refused too: both plans took it off the account. Two older
  plans can share a procedure, as before.
- **The plan's sheet,** printed or signed, takes its schedule and the guarantor from one more answer of the plan, as it is stored then (`PayPlanSheetData`). The saved cards that pay the plan are asked for only when the sheet has their field, for the patient and
  the plan's guarantor.
- **The payment and the claim that are opened from the plan's grid** are read then, by the plain readers ([PLAIN-READS](PLAIN-READS.md)).
- **Still read from the database:** what every sheet reads for the texts of its layout.
- **Taken from the answers when they are there:** the status of a dynamic plan's procedures (`Production.ProcStatus`) and of an older plan's credits (`CreditedProcedures`), the periods without a charge (`PeriodsSkipped`), and whether a plan is
  dynamic (`IsDynamic`, on a plan's charge and in `OnPlans`). An API of before leaves them out. Then the procedures and the plans are a second question (`listProcedures`, `listPayPlans`), and the periods are worked out from the charges and the
  projection, which a closed plan doesn't have.
- **Whether the family has the insurance of an insurance plan** is `InsurancePlan.IsOfFamily`. The program writes "(other fam)" before the carrier only when neither the subscriber nor anybody it covers is of the family.

### P6, built

Switched off, with [LedgerListsTests.Payment](../../tests/OpenPmsApiTests/LedgerListsTests.Payment.cs). `PaymentEditData` is the one answer (`getPaymentEdit` or `getNewPaymentEdit`) of the window, and `PaySplitEditFacts` what the window of one split shows.

- **The splits that the window suggests** are compared both ways for made-up accounts, row by row ([LedgerListsTests.AutoSplit](../../tests/OpenPmsApiTests/LedgerListsTests.AutoSplit.cs)): families and super families, payment plans, money that is on
  nothing, adjustments below 0, insurance, planned work, and the preferences that change the rule.
- **Edit Payment** is one question, covered until the answer is there. What is owed comes without the payment's own splits; the program's own code puts the splits of the screen on it (P4) and suggests new ones. Taking splits away and making them again asks nothing.
- **The type None and the super family's box** ask once more, because what is owed is another list then. Until it is there the lists of charges are empty; Pay and Save wait for it.
- **A later answer** brings newer charges. The payment, its splits, what is typed and what is selected stay. While a window or a question is open over the payment, nothing changes under it.
- **Transfer** is made from the family's charges. When the API says why none can be made, that is said before the splits are cleared.
- **The save** takes the version that is shown and reads nothing before; what somebody else changed is said. What the API checks at the save (unearned money below 0, a plan that is paid too much, the accounting lock, the limit of a transfer) the window no longer looks up.
- **Edit Payment Split** shows what the payment's window has. Only a patient who is not in it, a plan or an adjustment that is chosen, is asked for, once for each patient.
- **Saved cards** come without tokens. The token comes with the start of the transaction (P10).
- **Different from the database:** a stored split whose amount was changed on the screen counts with the new amount at once; the adjustments that are on nothing are set against the charges before the splits of the screen; a procedure that is neither planned nor completed shows its fee only.
- **An online payment that is voided or given back** goes by what the window's answer has of it: company, number, amount, clinic. A voided one of Card Transactions goes by the list's row.
- **Before a card is charged** the start of its transaction refuses what the window looked up: a locked accounting transaction, or one that can't be changed.
- **A payment without splits,** and money paid ahead that is given back, go by the plain readers of payments, splits, patients and claim procedures ([PLAIN-READS](PLAIN-READS.md)).
- **Who of `Patients` is in the super family** is in the answer (`IsInSuperFamily`).
- **The order of charges of one day** decides which one the automatic split pays first, and it is the same as before (compared with the service for new payments). Splits of one day, which only a transfer lists, can come in another order: the program's own sorting leaves them in any, and no split is made by it.

### P7: voids and refunds that the server sends

The specification has it since its commit `3f60cff3` ([card transactions](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/reference/card-transactions.md)). The program's client has it (specification `8b5721a`): voids and returns of the three, and PaySimple's saved cards. What "Published later" below names comes with the client's next version. No window gets a new box and the messages of today stay.
It is built for what the client has. Until an API lists the features, the program does what it did.

- **Where it is.** `CardServerCalls` runs a transaction and waits for it, `CardRunL.Server.cs` is the one place that goes by `RunBy`, and `CardStart.CanRun` is set by a window that can handle it: `FormPaySimple.CanServerRun`, the
  void and the return on a saved card at Global Payments V2, X-Web's void and return. A new card, a card typed for one time and a terminal are this computer's.

- **Who sends.** The program sends `CanRun` only where `/cardtransactions` lists the feature `CardCallsByServer`, and goes by `RunBy` of the answer alone: left out or `Workstation`, it sends as today; `Server`, it asks for no token, calls
  `runCardTransaction` and sends nothing itself; any other word, nobody sends, and staff read that the program has to be updated. One rule, in `CardRunL`, for all windows. For a transaction of the server's the program keeps no "not sent" of
  its own and reports no result.
- **The number of the original** goes with every void and refund that has one: X-Web's from the row, PaySimple's from Ref Number, Global Payments V2's from the payment. With `CanRun` another number than the original's is refused (422), and staff
  read which one the payment has. `original_unclear` (409) asks for the number where the window has a box for it (PaySimple), else says to void it at the card company. It never comes for a return on a saved card.
- **Before it is run** the window shows what the answer of the start says: the test gateway (`IsTest`), and the account of another clinic (`AccountClinicNum`; 0 is the practice's own), which staff agree to first. On No nothing is run, and
  nothing has to be taken back. When staff answer so late that it ended as `NotSent` without a `ResultCode`, they read that it waited too long, was not sent and can be started again.
- **Waiting.** A background call behind the progress that the windows have; the window can be closed, and the transaction goes on. While it is `Sent`, or `Approved` and `Unfinished`, the window asks `getCardTransaction`, which only the program
  that started it may read with the rights of the run. Four minutes after `DateTimeSent` it stops and points to Card Transactions.
- **The end** goes by `ResultCode`, with `ResultText` for staff; a code that the program doesn't know shows the text. `NoAnswer` is the charge in doubt of today. The payment is written by the server: the window reads it again and takes
  `NoteText` only for the note of an insurance payment. `ReceiptText` is printed from the answer of the run or of `getCardTransaction`; the list doesn't have it. PaySimple's has no name and no expiration that staff typed.
- **PaySimple's window** checks neither the card's number nor its expiration for a void or a return, and keeps its question that the whole payment goes back, with the amount where the payment is known.
- **Edit Payment around it.** PaySimple's button checks that the payment's clinic has its settings (`HasPaySimple`) before a card is chosen: for a transaction that the server sends, only the payment type is checked, and nobody is
  sent to the setup for the account of another clinic. The void that the window sends by itself when a payment with a charged card is cancelled goes the same way as any other void: started with `CanRun`, and sent by whoever `RunBy` names.
- **A sale on a card or bank account saved at PaySimple** goes the same way (specification `cf897298`). The start asks PaySimple which account of the practice knows the card, so it runs behind the progress too, and
  `AccountClinicNum` is right before staff go on. A sale that is not found afterwards stays in doubt: `ResultText` says what the look saw, and a person decides. When an approval is found after a person had said "not charged",
  an alert names it (`card_transaction_found`); it is shown like the other alerts about cards. The window sends no token and none is read for it.
- **Removing a card saved at PaySimple.** With the server's way the window first removes the token of another card company, as today, then calls the delete with `AtProcessor`. `processor_refused`: the card stays, and staff read PaySimple's words.
  `processor_unclear`: the question of today, "Do you still want to delete the card", with `detail` as the reason; on Yes the delete is sent again without `AtProcessor`.
- **Published later** (specification `4ec91df`), for the client's next version: the answers of `runCardTransaction` and `getCardTransaction` have `PaymentETag`, the version that the open window's Save takes, so that the payment
  is not read again only for it. `card_account_missing` (409): no account of the practice is known for the card, and staff read that it has to be saved once more. The account is that of the newest approved transaction on the
  card, else that of the card's clinic. Another transaction on the same saved card that is `Sent` or in doubt holds a new one back, at every card company. A change of a saved card is refused first where only a workstation can make it
  (`by_workstation`, X-Charge's own cards).
- **Not changed:** the terminal window of PayConnect gives a card its source before it looks at another token of the card, so a card with a token of X-Charge too is listed as PayConnect's. Which source it should have decides who runs
  its recurring charges; that is a choice, not part of this.
- **Tests** (`LedgerCardServerTests`, `CardServerTests`): the table of `RunBy`; each state and code in each window; a window that is closed while it runs, and one that stops after four minutes; no call to a processor and no token asked for in any test of the server's way.

### P8: terminals and card pages

Built, switched off. The design has everything: [api-card-windows.md](../specs/api-card-windows.md). It goes on from P7: the start says `CanWait` where the API lists `CardWaitsByServer`, and a transaction with `RunBy` `Server` is watched (`CardWait`) and left before its window closes.

- **Also PayConnect with a saved card, its voids and refunds** are the server's now. One that somebody signs for on this computer's pad goes there only where the API lists `SignedByServer`; the signature follows the approval (`signCardTransaction`).
- **A card window that was left** closes Edit Payment without a save, because the server enters an approval with what was on the screen when it was started.
- **A state that the program doesn't know** is in doubt. P7 read it as not done; `CardStates` is the one place for all windows now.
- **Tests:** `CardWaitTests`, `CardPageTests`, `CardWaitWindowTests`.

### P9: the EOB and amendment window

Built, switched off (area `Images`), with [EobWindowTests](../../tests/OpenPmsApiTests/EobWindowTests.cs). No new operation: the list is `listEobAttaches` by its payment or preauthorization, a file is `getEobFile` or `getEhrAmendmentFile`.

- **The list and each file are waited for** behind the progress window that a practice with cloud storage has today. A refusal, or no answer, is said in the server's words; a file that is missing is said as before.
- **The files are copies**, wherever the practice keeps them: for the viewer one that is deleted with the window, for another Windows program (double-click) one that is read-only. Today that program opens the stored file itself in a practice with a document folder, and what somebody saves there changes the EOB; with the API it has to be imported as a new one.
- **Delete** reads the EOB and the date of its payment first, for the right Insurance Payment Edit; the server checks it again.
- **The same rows and files elsewhere:** the EOB scans of a claim's attachments, and the question before a preauthorization is deleted. Whether a payment or a claim has an EOB comes with the answer of its own window ([READS-INSPAY](READS-INSPAY.md)).

### P10: a saved card is run without its row

Built, switched off, with five tests in [LedgerListsTests.Cards](../../tests/OpenPmsApiTests/LedgerListsTests.Cards.cs). No new operation: `startCardTransaction` answers with the card's token for the company that is asked (`Card`) where the program sends the transaction, and with none where the server does.

- **Until the start a card has a mark** (`CardTokens.ON_FILE`) for each company that has a token for it. So every place that asks whether there is a token goes on as it did, in Edit Payment and in the windows of the card companies.
- **`FormPayment.StartCard` is the one place** that puts the token where the mark is. An answer without a token ends the transaction as not sent, and staff are told; a void needs none. The mark itself is sent to nobody and recorded nowhere.
- **The card that is run is a copy.** Its token is gone with the run and never in the list of the window.
- **After the run** the cards are read once (`listCreditCards`), and the one that was run or saved is chosen by its number, not by its token. When they can't be read then, the window keeps those it has: the run is over, and nothing of it depends on them.
- **"This card shares a token with another card"** (X-Charge) is `IsTokenShared` of the list.
- **Global Payments V1's page, run by the program,** goes to the account of the card's clinic. The database's way looks for the first answer of the card company with that token before that. Only an API that doesn't run the page itself (`CardWaitsByServer`) comes there.
- **One saved card by its number** (`getCreditCard`): the card that a question names as entered since.
- **PaySimple's cards go the same way, on one condition:** the API has to run PaySimple's sales on saved cards and remove such cards by itself (`CardCallsByServer`, `RemovedAtProcessor`), and the practice has to have PaySimple switched over there. A computer gets no login of PaySimple for a saved card ([READS-L1](READS-L1.md)), so without that such a card can't be charged.
- **Edit Credit Card, a change or a deletion:** the API has X-Web, Global Payments V1 or PaySimple do it (`updateCreditCard` and `deleteCreditCard` with `AtProcessor`).
  - A deletion that the company refuses leaves the card, as before. When the company gives no clear answer, or isn't the server's here, staff are asked whether to go on in Open PMS alone.
  - A new expiration that the company doesn't have is asked about in the same way: until now it stopped there. The terminal program of Global Payments V1 is not asked first any more.
- **X-Charge itself** is asked by this computer, as before. Its login and the token of this one card are one answer of `showProgramLinkCredentials` (`CardToken`), asked for each start and kept nowhere. When a server doesn't say it yet, the window says that the card stays as it was. A card that X-Charge doesn't hold (`no_token`, `other_source`) is changed or deleted here.
- **A payment of the patient portal that is given back** (X-Web): the server finds the card by the payment, so the window shows the card as the list has it, and nothing is looked up.
- **Not part of it:** a card saved on Global Payments V1's page that the program runs itself looks in the database whether the token is there already. Where only the reads go through the API, as in their trial, nothing is started there, and the rows are read.

### P11: the login of a card transaction that this computer sends

Built, switched off, with [ProgramLinkCredentialTests](../../tests/OpenPmsApiTests/ProgramLinkCredentialTests.cs). Once the settings of the program links come through the API ([READS-L1](READS-L1.md)), they don't have the passwords. Three calls are this computer's own: X-Charge's program, Global Payments V1's terminal, and PaySimple with a number that staff typed.

- **Asked for just after the start,** for this transaction alone (`showProgramLinkCredentials` with `CardTransactionNum`), at the one place where every window starts one (`CardRunL.Start`). Settings that still have the password are used as before, and nobody asks.
- **Refused:** staff read why, nothing is sent, and the transaction ends as not sent.
- **It belongs to the run** (`CardRun.Login`) and is gone with its result, as the card's token is. The calls to the company take it only while they are made (`CardLogins.Use`). It is in no log.
- **X-Charge's command line** is made ready before the start and gets the password after it (`CardLogins.Fill`).
- **Before it is switched on** the program asks whether the server makes all the other calls, and whether the practice has switched its card companies over (`CardCompanyCheck`; [READS-L1](READS-L1.md), "The rule for switching on").
- **The void when a new payment is cancelled** goes the same way at X-Charge and at the terminal. Everything else that needs a login is the server's call. When Global Payments V1's terminal did not void, the server does it over the
  company's web service, as a transaction of its own (`VoidAtServerAfterTerminal`). **Deviation:** not when the terminal may have voided it. That void is in doubt, a person settles it, and nothing is sent a second time; the program asked
  the web service then too. Whether the company takes the void of a terminal's charge over its web service shows only when it is tried. Refused, staff read that the charge still stands and can be voided at the terminal; without an
  answer it is in doubt, as every other.
- **What the server doesn't send is not sent at all.** X-Web and Global Payments V1's page have no login here (`CardLogins.AreLeftOut`). Should the server leave such a transaction to this computer, because the practice has not switched the
  company over, `CardRunL.Start` ends it as not sent and says so, before anybody is asked.
- **PaySimple with a number that staff type** needs the patient's customer number at PaySimple: the patient's link of that kind (`listPatientLinks`; written by hand in `PaySimpleCustomers` until the client has it). When it can't be read,
  nothing is sent, as PaySimple would get the patient a second time.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `915ce6c`, 2026-12-27), compared with them; where the two differ, this section holds.

**The windows' answers are there:** `getAccountCharges`, `getPaymentEdit`, `getNewPaymentEdit`, `getPayPlanEdit`, `getNewPayPlanEdit`, `getAdjustmentEdit`, `getNewAdjustmentEdit`, and `listAdjustments` with `Unattached`. They are operations of their own; `WholeETag` or `RowETag` in them is what the save takes.

| | In the specification | What the program takes from it, or does |
|---|---|---|
| Section 2, `Links` | not there: each charge has `LeftAttached` and `Left` | one answer serves both settings. The two agree with "explicit" and "explicit and implicit" |
| Sections 2 and 3, `Transfer`, `AsOf`, `Planned`, `ExceptPayNum`, `Offsetting`, `InsuranceOverpaid`, `Unattached` | there | one question for each window of section 1. Tx Credits of an old plan asks with `Scope=Family` and shows the patient's: credits of the family reach them |
| Section 3, Auto Split | `Credits` with what each still has | the program puts the screen's splits on `LeftAttached`, then the credits, then the new payment. Adjustments that offset each other are taken from `AmountOriginal`, `Splits` and `OnPlans`, before the screen's splits, and set off again after them |
| Section 3, settled charges | all come, `SettledLeftOut` is 0 | as recommended until the shorter answer is proved (Y1) |
| Section 4, a transfer in Edit Payment (type None) | `IsTransfer` | shows the account. The transfer itself is `createIncomeTransfer` with `PreviewOnly`, once, when the button is pressed: one rule, not a second in the program |
| Section 4, balances before the payment | not there | right: the window reads them and shows them nowhere |
| Section 4, `Allowed` | not there | right: the program decides by its own rules from the dates, the deposit, `IsReconciled` and `IsPast48Hours`; the save has the last word |
| Section 7, the buttons of the Income Transfer Manager | `CanTransfer`, `CanTransferFifo`, `Problems` | nothing to work out |
| Section 7, transfers of the family | `listPayments` with `PatNums`, `PayType`, `PayDateFrom`, `PayDateTo` | payments of type 0; `Parts=Transfers` is not needed |
| Section 8, a plan | `getPayPlanEdit` with `Figures`, `Splits`, `Payments`, `InsurancePayments`, `Production`, `Projected`, `ChargesDue`, `OrthoCaseNum`, `Signature` | all of section 8. The running balance is the program's |
| Section 9, Select Payment Plan of a claim | `listPayPlanFigures` for the plans a payment may go to: patient, date, category, total cost, balance, due | asked when there is more than one plan. For a patient's payment the plans are in `getPaymentEdit` |
| Section 12, a repeating charge | `getAccountModule` has the charges with `IsEnabled`, and `BillingCycleDay` with the patient | `HasActiveRepeatCharge` is not needed (Y10, second half) |
| Section 13, saved cards | `listCreditCards` in their order, without tokens, notes with card numbers masked | all of the list |
| New: approved cards on no payment | `listOpenCardApprovals` | asked before a card is charged, voided or refunded; a call of its own |
| Y3, a charge paid meanwhile | `overpaid_procedure` counts the account at the moment of the save and names what is overpaid; for an adjustment and a plan's charge from the version that serves `getPaymentEdit` | answered: a question, never a refusal. `Basis` is not needed |
| Y12, decided (owner, 2026-12-27) | "All" is the clinics that the user may use and rows without a clinic | |

**What Auto Split needed besides is in it,** so it can give what it gives today: a plan's charge with its `Guarantor` and `IsPlanned`; `PayPlanDebitType` of a credit and of a split; insurance payments by total added up for one claim, patient, provider and clinic, those that come to 0 or less left out; the order of `Credits`; what the payment's own splits are on, always; `AsOf` left out as no limit; a procedure that insurance overpaid, below 0 by what the patient paid on it. Also there: `WriteOffEst`, `AmountAvailable` as the program has it, `ExceptPayNum` in the preview of a transfer, the date and provider of the splits on an adjustment, and which adjustments `Unattached` leaves out.

**The order of `Credits`** decides which charge is paid: insurance payments by total by their first row; splits by patient and number; last those of a plan that are of nobody in the group, by date, plan and number.

**The lists of part 5 are there too:**

| | In the specification | What the program takes from it, or does |
|---|---|---|
| Section 12, the change of many | `updateRepeatChargeAmounts` with `PreviewOnly`: the charges with the patients' names | asks with it, then sends the change. The change takes what fits by then, and its answer says what was changed |
| Section 13, one card's payment plans | `listCreditCards` with `WithPayPlans`: the plans a charge may pay and any that a card pays now, with figures and names | YB1 ends with it: the present plan is always in the list |
| Section 14, the list due | `PatientName` in the row | no read of the patients |
| Section 14, the history | `listRecurringChargeHistory`: `DateFrom`, `DateTo`, `ClinicNums`, `Statuses`, `IsAutomated`, by time and number, a page at a time | every column of the window. An `ErrorMsg` comes with each row |
| Section 15, Card Transactions | `Patients`, `Payments` and `Adjustments` beside the page; a payment that is not among them was deleted. `listLedgerSaves` has names too | no read of its own |
| Section 15, the portal's payments | `listPortalPayments`: approved ones, and declined ones of X-Web; both days whole; `PaymentExists`, `CanVoid` | YB4 ends with it. Leaves out those whose `PayNum` is in Card Transactions too |
| Section 15, Online Payments | `listOnlinePayments` by days, states and sources, by clinic, date, name and number | takes it in place of `listPayments` |
| Section 15, X-Charge's own report | `importXChargeTransactions`, then `listXChargeDifferences` for the comparison with the payments | five reports of one window, each asked for in `Parts` |
| New: CareCredit Transactions, and an invoice for a super family | `listCareCreditResponses`; `listInvoiceChoices` | they were not in this note |
| When an open list is out of date | the events `recurringcharge.*` and `creditcard.*`; an open list compares its rows alone | whoever opens or refreshes a list asks the server, and so does Send |
| Y4 and Y13, screens of the saves | transfers name `getAccountCharges`, the saves of a plan `getPayPlanEdit`, cards `listCreditCards`, one adjustment `getAccountModule`, settling a charge in doubt the three lists | `runRecurringCharges` names none: the lists follow its events. `setCreditCardOrder` names `listCreditCards`: Up and Down in Credit Card Manage are one call |

**Still open:** only the shorter answer without settled charges (Y1). It keeps no window from being built.

# Part 1. What is owed: `getAccountCharges`

## 1. What is read today

PE `GetConstructChargesData` reads for all patients of the family, or of the super family: all splits ever made, all completed procedures (the treatment planned ones too when asked), claim payments by total, payment plans with their splits, charges and links, all adjustments, all claim procedures. For plans of patients outside the family the same once more. Then `ConstructAndLinkChargeCredits` puts each credit on its charge.

| Window | For whom | Links | Special |
|---|---|---|---|
| Edit Payment | family, or super family | explicit, then implicit | this payment's splits as they are on the screen |
| Edit Payment, type None | family, or super family | explicit only | the same |
| Income Transfer Manager | family | explicit only | as of a date |
| Attached production of a dynamic plan | family, one patient shown | explicit only | with planned procedures; adjustments do not offset each other; what is on a plan is left out |
| Tx Credits of an old plan | family, one patient shown | explicit only, or both | with planned procedures |
| Add Multiple Adjustments | one patient | by the choice of credits | insurance overpayments count |
| Select Procedure | one patient | a **second rule** of its own: `AccountModules.GetListUnpaidAccountCharges` | the splits on the screen |

## 2. The question

`GET /patients/{PatNum}/AccountCharges`, with `Scope` (`Patient`, `Family`, `SuperFamily`), `Links` (`Explicit`, `ExplicitAndImplicit`), `AsOf`, `Planned`, `ExceptPayNum`, `Offsetting`, `InsuranceOverpaid`, `Unattached`.

**Each entry:** kind (procedure, adjustment, plan charge with interest or principal, unearned, unallocated split, claim payment by total), key, date, patient, provider, clinic, plan; the original amount, what is available and what is left; for a procedure code, tooth, status, tax and description, the fee and what was written off, paid and estimated by insurance, adjusted and paid by the patient; for an adjustment its type; for a plan charge principal or interest, and whether it is an offset. Of patients outside the family only plan charges.

**Beside the entries:** the patients named (name, clinic, provider, guarantor), those outside the family too; unearned money by type and hidden or not; the reasons why a transfer cannot be made for this family (3.19, 8 of the ledger's design), so FIT does not find out by a refusal.

**The rule** is that of the ledger's 3.19, the service's own port, which `createIncomeTransfer` uses already. One rule for all: the second one in Select Procedure ends (Y2).

## 3. Edit Payment works on

Staff change splits on the screen, and after each change the window works out again what is left. This stays the program's engine, as the ledger's design has it ("Who computes after the move"): a call for each key would be too slow. So it must have in memory what the engine needs:

- **With `ExceptPayNum`** the answer has the charges as they are without this payment. Then the program puts the splits of the screen on them. No second read when a split is added, changed or taken away, or the preference for the patient is ticked.
- **What is settled need not come.** A charge whose explicit links bring it to nothing, and the credits that did it, change nothing later: no implicit link reaches them. The answer leaves them out and says how many. A family of twenty years has thousands of them and perhaps ten open ones. The window shows settled charges only when a split of this payment is on them; those always come.
- **It is proved, not believed:** the shared test data of the ledger's design (its part 11) run both ways, whole and shortened, to the cent. Until that holds, the answer comes whole (Y1).
- **A new question** only for: super family on or off, type None on or off (other links), a changed patient. Each keeps the splits on the screen.

# Part 2. Payments

## 4. Edit Payment: `getPaymentEdit`

`GET /payments/{PayNum}/Edit`, and `GET /payments/NewEdit` with `PatNum` for a new one, like the two of appointments. The window has two to three dozen reads when it is opened.

| In the answer | Today |
|---|---|
| The payment, its splits, `ETag`, card transactions, accounting transaction | `getPaymentWhole` has these |
| `AccountCharges` as in part 1, for the family; `SuperFamily` as a part of its own | PE `GetLoadData` |
| Family; whether there is a super family | `Patients.GetFamily`, `GetSuperFamily` |
| Payment plans to attach to: open, without insurance, whose guarantor is the patient, else those of the family's patients; with category, date, total cost, balance, due now | `PayPlans.GetValidPlansNoIns`; the figures only when Select Payment Plan opens, with all charges and splits of these plans |
| The patients' names for splits outside the family | one read for each unknown patient |
| Deposit: number, date, amount, whether it is locked. Accounting: the account's name, whether the entry is reconciled or older than 48 hours | `Deposits.GetOne`, `JournalEntries.GetForTrans`; checked at Save |
| Saved cards of the patient, without tokens: masked number, expiry, company, usable for which button | `CreditCards.Refresh` |
| CareCredit, X-Web and PayConnect answers of the payment: company, state, number; what a void needs | three reads |
| The recurring charge it came from | `RecurringCharges` |
| `Allowed`: change, delete, new splits only, and why not | `Security.IsAuthorized` with the dates; stays as the program does it, the answer confirms |

**In memory already:** payment types, unearned types, clinics, providers, the accounts for payment types, card companies' settings.

**Two at once.** What the save needs of the payment is its `ETag`. What it needs of the charges is not: a charge paid by somebody else a minute ago is no reason to refuse, and today nobody is warned. The save already answers `UnallocatedSplits`. Recommended: `savePayment` takes the answer's `Basis` and says "the account has changed" as a question, not a refusal, when a charge that this payment pays has less left than the split (Y3).

**Before Save** the window asks six more questions: whether plans are overpaid, how much unearned there is, whether an allocation is needed, the stored splits. With the answer above all are in memory; the last word is `savePayment`'s.

**Payment, Delete and Refund** need nothing more. The account's screen comes with the save (READS-RD6, A5).

## 5. One split, and what it can be attached to

Edit Payment Split has no save of its own and should have no read:

- **The procedure's figures** (fee, write-off, insurance paid and estimated, adjusted, paid before) are in the entry. Today FSE reads all claim procedures, all adjustments and all splits of the patient for one procedure, again after each attach and detach.
- **Select Procedure and Select Adjustment** show the entries of the patient. For a patient outside the family (the box "From another family") it is the question of part 1 with that patient.
- **The payment plan:** the oldest charge due, from the plan's entries. A plan of a patient of another family with a guarantor in this family counts too.
- **Merged patients** are left out of the list of patients: `Family` says who was merged.

A split that staff took away in the window but have not saved is known to the window only. Select Procedure counts it as paid (YB3).

## 6. Prepayments

What is unearned, of whom, of which type and still free, is in the entries. The hidden types (planned prepayment) and that of payment plans are marked. Allocate Unearned opens Edit Payment with the amount and needs nothing else. The repeating charge that uses unearned money works in the service.

## 7. Income Transfer Manager

**Opening it writes:** it first transfers claim payments by total (`transferClaimsPayAsTotal`), when the user may. A read must not do that, and the window must not wait for it. The window sends the save, and that names the screen; so both come in one call, and without the right only the read is made (Y4).

**The question:** `getAccountCharges` with `Links=Explicit` and `AsOf`; the transfers of the family (payments of type 0: date, clinic, who paid), by date: `listPayments` lacks a choice by type and by several patients. Better they come as `Parts=Transfers`.

**The grid** groups the entries by patient, provider and clinic, leaves out the groups that come to 0.00, and "Show breakdown" adds the kinds. All from memory. Whether the buttons Transfer and FIFO are of any use is worked out twice more today; `createIncomeTransfer` with `PreviewOnly` says it, but is asked only when a button is pressed. The entries tell enough to grey them.

A changed date is a new question. The preview's `Basis` guards the transfer, as designed.

# Part 3. Payment plans

## 8. The plan: `getPayPlanWhole` with `Parts=Window`

The operation brings the plan, charges by date, links, what was paid, and whether a save stopped. A window needs beside it:

| | Old plan | Insurance plan | Dynamic plan |
|---|---|---|---|
| Names of patient and guarantor, the patient's clinic and provider | yes | yes | yes |
| Payments: one row for each date and payment, with type, check number, splits' principal and interest, charge | `PaySplits.GetForPayPlan` | claim payments, bundled: `ClaimProcs.GetBundlesForPayPlan` | as the old plan |
| The insurance plan's name | | yes | |
| Production: date shown, date of the production, provider, clinic, description, amount, override, what was charged and paid | | | `PayPlanProductionEntry.GetProductionForLinks` |
| The charges to come, for the whole life of the plan | in the charges | in the charges | `listProjectedPayPlanCharges` |
| Overcharged | | | PP `GetOverChargedPayPlans`, ten reads for one plan |
| On an orthodontic case | | | `OrthoPlanLinks` |
| Signed, and whether the signature still fits | `getPayPlanSignature` | | the same |
| Total cost, due now, accumulated due, principal paid, balance | worked out | worked out | worked out |

**One source per figure.** The five sums are in the Account's table of plans too (READS-RD6). They are the service's in both places. The running balance in the schedule stays the window's subtraction, since staff hide past rows.

**Splits of a plan without a charge,** left after Clear or Recalculate, are among the payments with charge 0; they are never dropped.

**Opening a dynamic plan writes:** the charges due are issued first (`issueDynamicPayPlanCharges`). The service's job does that every night, so on most days there is nothing to do. As in 7: the window sends the save and names the screen, only when the answer says `ChargesDue`. Then a plan that is only looked at is one read (Y4).

**A plan being changed on the screen.** Create Schedule, Recalculate and a change of terms are worked out by the program for a plan not saved yet; for a stored one the projected charges are the service's. That is so today and stays. When the projection cannot be read, the window says so and shows what was issued.

**New plan:** `GET /payplans/NewEdit` with `PatNum`: the names, the clinic, the provider, templates of the clinic, whether the guarantor is with a collection agency. The same for a plan opened from an orthodontic case, whose procedures are chosen already.

## 9. Production, credits, charges

- **Add production** (`FormProdSelect`): `getAccountCharges` with `Links=Explicit`, `Planned`, no offsetting, and `Unattached`: what is on no other plan. Today the whole family is read again each time the button is pressed, and the plans' credits and links by two more reads.
- **Tx Credits of an old plan:** the same, with the entries of this plan's credits; "Show implicitly paid" is the other kind of link and a new question.
- **Edit, delete, zero out a charge:** whether a payment is on it is asked by a read for each click; the payments of the plan are in memory. The save checks.
- **Print and Sign:** the sheet's figures are those of the window. No read.
- **Select Payment Plan** (from a payment, a claim, a claim payment): for the plans offered: date, patient, category, total cost, balance, due now, active. The caller's answer has them (4), for claims `PaymentEntry` (READS-RD6).
- **Templates:** a small table; `listPayPlanTemplates`, by clinic.

**What makes a plan's screen old:** `payplan.*`, `payplancharge.*`, `payplanlink.*`, `paysplit.*`, `payment.*`, for an insurance plan `claimproc.*` and `claimpayment.*`; for a dynamic plan also `procedure.*` and `adjustment.*` of the patient (a completed procedure changes the schedule), and the date. A window in which staff have changed something is not filled again by itself; it says that the plan has changed, and the save's `ETag` decides.

# Part 4. Adjustments and repeating charges

## 10. One adjustment

`getAdjustment` has the row. `Parts=Window` adds: the splits on it and whether it is on a plan (either greys Attach and Detach); the procedure's figures as in 2, **without** this adjustment; whether the guarantor is with a collection agency; the procedure's and the patient's names. For a new one from the Account these come with `AdjNum` 0 and `ProcNum`.

Today the window reads all claim procedures and all adjustments of the patient for the one procedure, at opening and after each attach. When it is opened from Edit Procedure, that window has the figures and passes them on.

**Select Adjustment** (from Edit Procedure): the patient's adjustments that are on no split and no plan, `Unattached`; `listAdjustments` cannot say this.

**Types** and the default percent are lists in memory.

## 11. Several adjustments

`getAccountCharges` for the patient, with `InsuranceOverpaid`. The three choices of credits (all, allocated, none) are: both kinds of links, explicit only, and explicit only with the credits not shown. The first needs other links. Both come at once with `Links=Both`: two figures for what is left in each entry. Then no choice asks again (Y1).

Added adjustments are put on the entries by the program until OK.

## 12. Repeating charges

- **The patient's** come with the Account. The window for one needs also the patient's billing day, and whether there is another active one: `BillingCycleDay` and `HasActiveRepeatCharge`, in the Account's answer.
- **The patient's name in the change of many** (`FormRepeatChargeEditMulti`): by code, amount, super family and start date: `updateRepeatChargeAmounts` with `PreviewOnly` answers how many and whose. `listRepeatCharges` cannot choose by amount or super family. Today it reads each patient for the log and once more for the file.
- **The run** (`FormRepeatChargesUpdate`) reads nothing. When it was last run is a preference.

# Part 5. Recurring charges and cards

## 13. The patient's saved cards

`listCreditCards` with `PatNum` has what Credit Card Manage shows: masked number, clinic, dates, amount, frequency, plan, active, and `TokensFor` in place of the tokens for the column of each company. **In the order of the list,** first the highest `ItemOrder`; then by key. Never a token.

**Whether another row has the same token** (`IsTokenShared`) is needed before a card is deleted at the company; it is there.

**One card** needs beside its row the payment plans it can pay, with total cost and the patient's name: open plans without insurance whose guarantor is this patient, **and the plan it pays now**, whatever that is (YB1). Today the window reads the patient for each plan. The next charge date is worked out by the program from what is typed.

## 14. Recurring Charges, and their history

**The list due** is `listDueRecurringCharges`, in use. The program still reads the patients' names from the database after it; `PatientName` belongs into the row, as `RecordReference` elsewhere (Y5). The list is one that is worked in: it is read again before Send, which stays.

**The history has no operation:** `GET /recurringcharges/History`, `DateFrom`, `DateTo` (a month is proposed), `ClinicNums`, `Statuses`, `Automated`, `Next`. Each row: number, patient and name, clinic, time, status, user or by itself, family balance, plan due, total, repeating amount, charged amount, the payment if it still exists, the error's text on demand. Order: time, then key. The range is always set. A changed filter within the range is answered from memory, as today. Events: `recurringcharge.*`, which the specification does not list; without them the window shows the state of its last Refresh, as it does now.

**Go to payment** from there is `getPaymentEdit`.

## 15. Card transactions

`listCardTransactions` fills the window but for two things:

- **Names:** patients, payments, adjustments are read from the database after the answer (FCT, `CardListNames.Read`). The answer should have the references with names (Y5).
- **The patient portal's payments** by X-Web and PayConnect are not card transactions and come from two tables of the program's by a query of its own (XW `GetApprovedTransactions`). `GET /cardtransactions/Portal`, by date and clinics: company, patient and name, amount, time, type, masked number, expiry, clinic, transaction, payment and whether it exists, voided or returned already. The token (`Alias`) that a return needs is not in the answer: the return is an attempt of its own and finds it at the service.

X-Web Transactions opens only while the ledger is saved by the program, and ends with that way.

**Online Payments** (`FormOnlinePayments`): payments by date, state (`ProcessStatus`) and source: `listPayments` lacks these two choices and the patient's name. The last 30 days and "pending" are proposed. Order: clinic, date, name; the order goes into the answer, as there is a `Next`. It opens from its alert as well: pending ones are few, but an office that never marked them has years of them, so the range stays.

**The registers' own report** (X-Charge, by file) is `importXChargeTransactions`, and its comparison with the payments a report (RD-8).

# Part 6. For the service

The verdicts: **BUG** the program is wrong; **OWNER** a choice for the owner, with our recommendation; **CLOSE (API)** the service adds it; **CLOSE (program)** the program adapts.

| | What | Verdict |
|---|---|---|
| Y1 | **`getAccountCharges`** by part 1, also inside other answers; settled charges left out with their number once the shared test data prove that no amount changes by it; `Links=Both` for two figures at once | CLOSE (API) |
| Y2 | **One rule for what is left on a procedure:** Select Procedure takes that of the ledger's 3.19. Figures differ from today's where unallocated credits are spread (by date there, by provider and patient first in 3.19), and the two windows then agree | CLOSE (program) |
| Y3 | **`savePayment` asks when a charge has been paid meanwhile.** Today two people can pay the same charge at the same time without a word, and the account has an overpaid procedure. Recommended: a question that names it, never a refusal | OWNER |
| Y4 | **Windows that write when opened** (Income Transfer Manager, dynamic plan): the save first, only when there is something to do, naming the screen: `transferClaimsPayAsTotal`, `issueDynamicPayPlanCharges` with `x-screens`; `ChargesDue` in the plan's answer | CLOSE (API), CLOSE (program) |
| Y5 | **Names in the rows** of `listDueRecurringCharges` and `listCardTransactions` | CLOSE (API) |
| Y6 | **`getPaymentEdit`** and the one for a new payment, by section 4 | CLOSE (API) |
| Y7 | **`getPayPlanWhole` with `Parts=Window`,** the one for a new plan, by section 8; `GetOverChargedPayPlans` as in READS-RD6, A8 | CLOSE (API) |
| Y8 | **`getAdjustment` with `Parts=Window`;** `listAdjustments` with `Unattached` | CLOSE (API) |
| Y9 | **Recurring charges' history,** with events of its own; the portal's payments; `listPayments` with `ProcessStatus`, `PaymentSource`, `PayType` and names | CLOSE (API) |
| Y10 | **`updateRepeatChargeAmounts` with `PreviewOnly`;** billing day and "has an active one" in the Account | CLOSE (API) |
| Y11 | **One card's payment plans,** the present one always among them | CLOSE (API) |
| Y12 | **"All" clinics in the portal's payments:** the user's, as in Card Transactions and Online Payments. The same question as P5 and R2 of READS-DEPOSITS and L2 of READS-RECALLS; X-Web Transactions takes every clinic today | OWNER |
| Y13 | **The saves name their screens** as in READS-RD6, A5: from a payment, plan, adjustment, card or charge the Account; from the lists of part 5 the list | CLOSE (API) |

**The size.** No budget before a measure. To measure on the trial's data: Edit Payment for the family with the longest history, whole and without settled charges; the same for the largest super family; a dynamic plan with 60 charges and 20 procedures. The calls: one to open each window, none for a split, one for another scope, none after a save.

# Part 7. The program's own bugs

All are in code that the move replaces. YB1 to YB3 are a few lines each.

| | Bug | Place |
|---|---|---|
| YB1 | A saved card whose recurring charge pays a payment plan that is not in the list (the plan got another guarantor since) shows "None", and Save takes the plan off the card without saying so. The next recurring charge then pays the account, not the plan | FCE `FormCreditCardEdit_Load`, and where Save sets `PayPlanNum` |
| YB2 | Select Procedure takes the credits of an old payment plan off a procedure only when the patient is the plan's guarantor. For a child on a parent's plan the procedure shows as wholly unpaid. Dynamic plans are right | FPS `FormProcSelect_Load`: `PayPlans.GetForPats(null,_patNum)` |
| YB3 | A split that was taken away in Edit Payment and not saved yet still counts as paid in Select Procedure; Edit Payment Split leaves it out | FPS `FormProcSelect_Load`, the loop over `ListPaySplits` |
| YB4 | The portal's payments of exactly midnight after the last day are listed too | XW `GetApprovedTransactions`: `BETWEEN` up to the day after |
| YB5 | Slow: for the figures of one procedure all claim procedures, adjustments and splits of the patient are read, again after each attach and detach | FSE `FillProcedure`; FA `FillProcedure` |
| YB6 | Slow: one read for each payment plan's patient, and one or two for each repeating charge | FCE `FormCreditCardEdit_Load`; `FormRepeatChargeEditMulti` |

# Part 8. Not read

The service's code; the seven card buttons of Edit Payment, whose calls are designed in the ledger's 4.2; the company's own windows; the printed plan and the receipt; the rest of FPP and FPD where they only work out amounts; finance and late charges, which are runs of the service; accounting, deposits (READS-DEPOSITS); the reports; plug-ins.
