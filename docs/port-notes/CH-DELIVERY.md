# CH-DELIVERY: a claim's delivery in Edit Claim and the outstanding claims (built)

Design: [consistency-fixes.md](../specs/consistency-fixes.md#1-f1-a-claims-delivery-state-in-edit-claim-and-the-outstanding-claims-ch-delivery),
section 1 (F1), with the owner's answer to its question 1 (2026-12-11: Send Again puts a failed claim back to Waiting to Send). Claims are on
the database path: the claim row stays the program's, and only the delivery is read from the OpenPMS API. No schema change, no new API
operation and no regenerated client: `listClearinghouseDeliveries`, `listClearinghouseMailings` and `cancelClearinghouseMailing` were called
already.

## Done

- **The logic** (`OpenPmsDentalBusiness/Eclaims/OpenPmsApiClaimDelivery.cs`, no window code): whether a claim was sent through the API
  (`IsSentThroughApi`, from its sends and prints), its newest delivery's state and the Delivery row's text (`GetState`, `ReadState`,
  `GetText`; a failed part's reason cleaned and at most 300 characters), the question before a claim is sent again (`GetResendQuestion`,
  `GetQuestionText`), Send Again's question and log line, Cancel Mailing for a claim sent again, the outstanding claims' cells
  (`GetOutstandingCells`, `ReadOutstandingCells`) and Claims to Send's **Sent again** (`ReadSentAgain`).
- **The client** (`ClearinghouseApiClient.GetNewestDelivery`): one claim's newest delivery (`ClaimNum`, `Limit=1`).
- **Edit Claim** (`FormClaimEdit.Delivery.cs`, the designer): the **Delivery** label and text at y 170 under Date Received, and **Claims to
  Send** and **Send Again** under them at y 197, in the window's empty space left of Insurance Plan and above Procedures; nothing of Open
  Dental's moves. Shown only for a claim sent through the API, read off the UI thread after Load and again on the event stream's delivery
  and mailing events while the window is open. Send Again (Claim Send; disabled when the window is read-only) asks first, quoting the
  reason, and sets Claim Status to Waiting to Send; Save writes it as any status change and logs "Delivery *n* failed at the OpenPMS API;
  set to Waiting to Send to send again." under the window's claim permission. Changing Claim Status from Sent to Waiting to Send, Resend
  and Send read the delivery again (in a progress window) and ask first while the claim is held, waiting to mail, being sent or its
  delivery could not be checked; a status change cancelled puts Sent back.
- **Outstanding Insurance Claims** (`FormRpOutstandingIns.cs`, `DisplayFields.cs`): the **Delivery** display field (default and available,
  after DateSent, 70 wide), filled in the window's existing progress action only when the field is shown and the computer has an API
  address; the Unknown cell's tool tip says why.
- **Grid** (`GridOD.FuncGetCellToolTip`): a cell's own tool tip, asked per row and column; a cell button's tool tip still wins.
- **Claims to Send**, Failed: the corrected line (open the claim and press Send Again) and **Sent again** for a failed delivery whose
  claim's newest delivery is another one; it opens on the view Edit Claim asks for (`ViewStart`).
- The how-to's Failed advice and a new section [A claim's delivery](../how-to/send-claims-through-the-openpms-api.md#a-claims-delivery),
  with its screenshot; the release notes; [ui-organization.md](../specs/ui-organization.md) row 53.

## Where the build differs from the design

- **The questions' buttons.** The program's message box has no buttons with their own words, so each question says what its buttons do,
  as Edit Claim's other questions do: a held claim asks Yes (open Claims to Send), No (change it anyway) or Cancel; a claim to mail asks
  "Cancel the mailing and continue?" (Yes or No); a sending claim, or one whose delivery could not be checked, "Change it anyway?".
- **The buttons' place.** Claims to Send and Send Again sit on their own row under the Delivery text, Claims to Send first, rather than
  after the text: a failed claim's reason can fill the row, and Claims to Send keeps its place when Send Again is hidden.
- **A new client method.** `GetNewestDelivery(claimNum)` beside `ListDeliveries(state)`, which is unchanged, rather than `ListDeliveries`
  gaining `claimNum` and `limit`: the same operation, and the paged list's callers are not touched.
- **Sent through the API.** The claim's newest send or print decides, not its newest Claim Sent entry: a claim printed or sent another way
  after Send Again shows no Delivery row, since the API's delivery is no longer where the claim is.
- **No permission** shows on the row as designed, and before a claim is sent again it asks as "the delivery could not be checked".
- **The outstanding claims** read the claims' sends and prints in one query (`GetHistoryForClaims`, a thousand claims a query) and ask the
  API only for those sent through it; when the API does not answer, only those claims show Unknown.

## Tests

- `OpenPmsApiTests`, `ClaimDeliveryApiTests` (12 tests, against the fake API; `FakeClearinghouseApi.Held.cs` filters by `ClaimNum` and can
  refuse (403) or drop the delivery list): each state's text, the newest delivery not an older failed one, the reason cleaned and bounded,
  no permission (nothing asked) and a 403, the API not answering, the question per state, Send Again's question and log text, Cancel
  Mailing's key and reason, the outstanding cells (Held before To mail before Failed, sent again since, only the API's claims, no claims
  asks nothing, all Unknown when the API does not answer), Sent again, and which claims were sent through the API.
- `BCLAIMTests`, `ClaimDeliveryDbTests` (2 tests, scratch database): Send Again's save writes Waiting to Send and its log line and keeps the
  claim's send in its history, and a print afterwards ends the API's delivery; the sends and prints of many claims read at once.
- `UiRefreshTests`: the layout snapshot has the four new controls; GridRules and FinalSweep pass.

## Gallery

G-CH-DELIVERY (`ClaimDeliveryGallery`; FitGallery states `FormClaimEdit#delivery-<state>`, `FormRpOutstandingIns#delivery`,
`FormClaimsHeld#delivery-failed`; the questions by `Gallery_ClaimDeliveryQuestions`, `OPMS_CHDELIVERY_QUESTIONS`): Edit Claim in each state,
Outstanding Insurance Claims with the Delivery column and Claims to Send's Failed at 100% and 150%, and the questions at 100% (Windows' own
message box). The before pictures are main's windows.
