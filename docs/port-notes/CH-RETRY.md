# CH-RETRY: retrying a failed claim delivery from Claims to Send (built)

Design: [clearinghouse-followups.md](../specs/clearinghouse-followups.md#10-ch-retry-retrying-a-failed-delivery), section 10, with section
12's question 1 answered by the specification's `MayBeWithPayer`. The owner scheduled it on 2026-12-12: "Do ... retrying a failed claim
delivery from Claims to Send (CH-RETRY)" ([owner-questions.md](../decisions/owner-questions.md#clearinghouse-follow-ups-2026-12-10)).
Claims are on the database path; the delivery is the API's, read and retried through it. No schema change.

## Done

- **The specification pin** moved to OpenPMS-Dental-API 36a5866 (linear after bb690c5): `MayBeWithPayer` on `ClearinghouseDelivery` and
  `ClearinghouseDeliveryPart`. `getClearinghouseDelivery` and `retryClearinghouseDelivery` added to `tools/api-client/operations.txt`; the
  client regenerated (`generate_api_client.py --check` passes).
- **The client** (`ClearinghouseApiClient.GetDelivery`, `RetryDelivery`): their own operation set (`OperationIdsRetry`), so an API that
  serves the held claims and not yet the retry says so on the click ("does not offer retrying a failed claim").
- **The logic** (`OpenPmsDentalBusiness/Eclaims/OpenPmsApiClaimsToSend.Retry.cs`, no window code): the retry as read (`GetRetry`: the first
  failed part's channel, attempts and reason, every part), whether the payer may hold the claim (`IsMayBeWithPayer`: the delivery's true,
  or a failed part's true or null), the question (`GetRetryQuestion`), the key `opms-dlv{DeliveryNum}-retry-{Channel}-{Attempts}`
  (`MakeRetryKey`), the read (`ReadRetry`) and the retry (`Retry`) with 409 and 422 in the API's words, what a click refuses
  (`GetRetryRefusal`: a claim sent again since) and when Retry by Fax shows (`IsRetryFaxShown`, HELD-FAX's test).
- **Claims to Send** (`FormClaimsHeld`): Failed shows **Retry...**, **Retry by Mail...** and **Retry by Fax...** in the send buttons' place
  (`panelRetry`; the send buttons were shown disabled there before). Retry by Fax is shown only for a selected claim whose payer's fax
  channel is Ok with Claims837; Failed now reads the payers, as Held does, on opening and on the event stream's read again. Each button
  checks Claim Send (the operation's `x-permission`), reads the delivery in a progress window, asks (Windows' own message box: Yes/No,
  the warning icon and No as the default when the payer may have the claim), retries in a progress window, says what happened and
  refreshes. Failed's line over the grid names Retry.
- The how-to's [Retry a failed claim](../how-to/send-claims-through-the-openpms-api.md#retry-a-failed-claim), with its screenshot; the
  release notes; the design's status and build plan; the roadmap; [ui-organization.md](../specs/ui-organization.md) row 62 and
  `entry-points.tsv`; the decision "CH-RETRY scheduled (2026-12-12)".
- **Fix (2026-12-16): a retried claim is marked Sent.** A claim saved Unsent in Edit Claim after its batch went, then retried from
  Failed, stayed Unsent once the API sent it: Retry resent the delivery and never touched the claim. Now `RetryAndMarkSent` retries and,
  when the API took it, `MarkRetriedClaimSent` marks the delivery's claim as the send path does (`Etranss.SetClaimSentOrPrinted`): unless
  Received (`R`) or Hold for In Process (`I`), `Claims.SetClaimSent` (`S`, `DateSent` the server's date, `DateSentOrig` kept when set; a
  claim already Sent is dated again). No etrans (the same batch is sent again), one Claim Send security log per claim marked, under the
  signed-in user; a retry by mail (Retry by Mail, or Retry of a failed mail part) is left to its mailing's print. The log line carries the
  claim and delivery numbers only. Design: section 10, "The claim is marked Sent". The API side needs no change.

## Where the build differs from the design

- **Same channel when the payer may have the claim.** The program allows it after the warning, whose default answer is No; Retry by
  Mail or by Fax gets the same warning. The owner decided this on 2026-12-12 ("Allow after warning (Recommended)"); the specification's
  wording, which said a client offers a same-channel retry only when `MayBeWithPayer` is false, is changed to match.
- **A channel that is the failed part's own** (Retry by Mail of a failed mail part) is sent as Retry (`{}`, the same key), so the two
  buttons cannot make two different requests for one retry.
- **Several failed parts.** The key and the quoted reason are the first failed part's (by the API's order), as the row's reason is; the
  warning is shown when any failed part may be with the payer.
- **A claim sent again since** (Failed's **Sent again**, CH-DELIVERY) is not retried: the click says so. The API would still take it.
- **The buttons end in "..."**: each asks a question first, as Mark Mailed... and Cancel Mailing... do; Retry by Mail and Retry by Fax are
  110 wide (Send by Mail and Send by Fax are 100) for the longer text.

## Tests

- `OpenPmsApiTests`, `ClaimRetryApiTests` (12 tests, against the fake API; `FakeClearinghouseApi.Retry.cs` answers
  `getClearinghouseDelivery` and `retryClearinghouseDelivery` with replays by key, 409 `not_failed` and 422 `channel_unavailable`, and
  `MakeFailedDelivery` gives a failed part its attempts and `MayBeWithPayer`): `MayBeWithPayer` false (the question quotes the reason and
  shows every part, `{}`, the key), true (the warning first, still allowed), true on another channel, null on a failed part (treated as
  true) and the delivery's own value; Retry by Mail's body, key and a replay; the key per attempt (a later failure is retried again);
  409 and 422 in the API's words; Retry by Fax shown only when the fax channel takes claims, and its body; the refusals; not served; the
  window's words translated, not the API's.
- `M2CLAIMFORMTests`, `ClaimRetrySentDbTests` (7 tests, synthetic claims on the scratch database): Unsent (sent before) and Waiting to
  Send claims retried become Sent today with `DateSentOrig` kept or set; Retry by Fax likewise, its log saying so; a claim already Sent is
  dated again; one Claim Send log under the user and no etrans each time; Received and Hold for In Process left; Retry by Mail and Retry of
  a failed mail part left; a retry the API did not take leaves the claim.
- `UiRefreshTests`: the layout snapshot has the four new controls (`Data/layout-snapshot/6.tsv`); GridRules and FinalSweep pass.

## Gallery

G-CH-RETRY (`ClaimRetryGallery`; FitGallery state `FormClaimsHeld#retry`, `OPMS_CHRETRY_BEFORE=1` for Failed as main shows it; the
questions by `Gallery_ClaimRetryQuestions`, `OPMS_CHRETRY_QUESTIONS`): Claims to Send's Failed at 100% and 150%, and the two questions
(the payer cannot have the claim; it may) at 100% (Windows' own message box, drawn at this desktop's scale). Approved by the owner
(2026-12-12, "Approve"; the after pictures are rows of [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).

## For the API's service

The program calls `getClearinghouseDelivery` before each retry and reads `MayBeWithPayer` on each failed part (null on a failed part is
treated as true) and on the delivery; it sends `retryClearinghouseDelivery` with `{}` or `{"Channel":"Mail"|"Fax"}` and the key
`opms-dlv{DeliveryNum}-retry-{Channel}-{Attempts}`, so a failed part's `Attempts` must grow with each attempt for a later failure to be
retried again rather than replayed. It shows a 409 or 422 problem's `title` to staff.
