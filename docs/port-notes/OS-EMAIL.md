# OS-EMAIL: the e-mail area and the chart's communication opt-outs through the OpenPMS API (built)

Design: [od-service-jobs-api.md](../specs/od-service-jobs-api.md#6-e-mail-the-inbox-checked-on-a-schedule), section 6 ("As specified"),
with the owner's answers in [owner-questions.md](../decisions/owner-questions.md): the e-mail area's four answers, the API's service being
private with the e-mail follow-up answers, and "Statements can't be opted out" (all 2026-12-12). The API's specification is pinned at
`4a16456` (`tools/api-client/spec-pin.txt`): the 43 e-mail operations and the two communication opt-out operations (OS-OPTOUT) are in
`tools/api-client/operations.txt` and the regenerated client. The service builds them from its designs (`docs/email-area.md`,
`docs/comm-optouts-area.md`, in the API's implementation repository).

Following the release rule (an area moved to the API switches with its release), both areas are routed on every computer, with no setting:
**e-mail** (`ApiArea.Email`, feature `EmailArea` on `/emailmessages`) and **communication opt-outs** (`ApiArea.CommOptOut`, feature
`CommOptOutArea` on `/patients`). When the API does not serve an area the program refuses its writes with the area's message, as the other
moved areas do; it never falls back to writing the tables. Reads (the inbox, the message list, the address list, templates) stay direct
reads of the practice database, which the API keeps.

## Done

- **Routing** (`ApiRouting`): the two areas, their operations and features, their step level (`2026121101`, no schema change of their own),
  and their names in the refusal messages.
- **The client** (`OpenPmsDentalBusiness/Api/Email/`, no window code): `EmailApiClient` (the operations), `ApiEmail` (the program's rows to
  and from the API's: messages, attachments, addresses, templates, autographs, Database Maintenance, Direct), `EmailRecipients` (the lists'
  check before they send, the reasons in words, the refusals), `EmailSignInFlow` and `EmailCredentialText` (sign-in and what the API holds),
  `EmailCertificateWindow` (Register Certificate's logic), `PatientCommOptOutsApi` and `CommOptOutEdit` (the chart's opt-outs).
- **Messages** (`EmailMessages`, `EmailAttaches`): save, read and unread, Change Patient, hide and delete through the API (with If-Match);
  one sending path, `sendEmailMessage`, for every sender with the purpose (Individual from the message window, Recall, Confirmation,
  Statement, PaymentFailure), signed or Direct; attachments are written under the name the API allocates (`allocateEmailAttach`) or sent as
  chart documents by number; Decrypt and Refresh of a received message ask the API; the Direct acknowledgement is the API's.
  Delete Old E-mail in Backup is `deleteEmailMessagesBefore`; Database Maintenance's e-mail fixes and clean-ups are `runEmailMaintenance`.
- **Email Inbox**: downloading on open and Refresh ask the API (`receiveEmailMessages`), and the inbox refreshes on the event
  `emailmessage.received` while it is open, so mail the API's own checks bring in shows without a click.
- **Edit Email Address**: saving, the password (write-only: the window says whether one is stored, beside the box) and the Gmail and
  Microsoft 365 sign-in go through the API. Sign-in opens the system browser on the API's authorize address and listens on this computer's
  loopback address for the answer, which it hands to the API (`completeEmailSignIn`); a device code is shown when the API asks for one.
  The tokens are the API's; Sign out asks the API. `Microsoft365Session` no longer writes a token into the row.
- **Email Addresses**: the interval says the OpenPMS API checks the inboxes.
- **Register Certificate** (Direct): the certificate and trust anchors go into the practice's key store at the API, for every computer.
  Check is a dry run of the import (nothing kept); Import asks before replacing a certificate the practice holds. A new address is saved
  before the window opens, since the certificate is kept for the saved address. Trusting a correspondent (Digital Signature's Trust) and
  the Direct address trust are the API's; the sender's certificate shown in the message window comes from the API's list.
- **Program Links > Gmail**: the OAuth client secret is sent to the API (`setEmailOAuthClientSecret`); the window shows only whether one is
  stored.
- **Recall List and Confirmation List**: before sending, they ask the API which patients it would skip for the purpose
  (`checkEmailRecipients`, a thousand a call), list them in **Patients Not E-mailed** (`FormEmailSkipped`: the patient, the reason and the
  list, with Copy and Close; [ui-organization.md](../specs/ui-organization.md) row 58) and ask whether to e-mail the others; a patient
  refused while sending (opted out, do not contact) is listed the same way. Until the practice sets its unsubscribe page the API refuses bulk e-mail
  (409 `unsubscribe_page_not_set`), and the lists say so and where to set it.
- **Statements** (Billing and `Statements`) send with the purpose Statement, and the recurring charges' failure e-mail
  (`RecurringChargeFailEmails`) with PaymentFailure; neither reads an opt-out (below).
- **Communication opt-outs (OS-OPTOUT)**: Edit Patient's **Exclude from** box reads `getPatientCommOptOuts` (Text or Email shown when that
  list holds All) and OK sends `updatePatientCommOptOuts` with If-Match, only the modes changed; a change made elsewhere meanwhile (412)
  reloads the box with a message and saves nothing. `CommOptOuts.Upsert` refuses while the area is routed. No window offers per-kind
  opt-outs, so none needed the kind names.
- **The unsubscribe page** (`Comm.Email.UnsubscribePageUrl`, part Comm, group Email) comes from the API's settings catalog, so Setup > CRM
  lists it with no change of its own.
- Docs: the how-to [Set up e-mail through the OpenPMS API](../how-to/set-up-email-through-the-openpms-api.md) with its screenshots, the
  CRM how-to's unsubscribe page, the vendor specs ([Google](../specs/vendor-direct/google.md),
  [Microsoft 365](../specs/vendor-direct/microsoft-365.md)), [M2-RECUR](M2-RECUR.md)'s opt-out line and the release notes.

## Removed (owner, 2026-12-12)

- **The Statements e-mail opt-out.** Statements can't be opted out ("Statement can't be opt-out"; "Remove it; failures always go
  (Recommended)"): nothing skips a statement or the recurring charges' failure e-mail for an opt-out, and no window offers Statements. The
  `commoptout` table is Open Dental's and is unchanged; the API refuses a list naming Statements (422 `statements_not_optional`).

## Where the build differs from the design

- **The program's own transports stay for the tests' direct mode.** SMTP, POP3, Gmail's and Microsoft Graph's code in the program is no
  longer used at a practice (every send and receive is the API's) but is kept, as the test assemblies run with the areas not routed and
  write the scratch database as the API would (`ApiRouting.FuncIsRoutedOverride`). Its tests (`Pop3Tests` and the vendor tests) keep running
  there; what moved to the API is tested against the stand-in API.
- **Database Maintenance's e-mail checks** still read the database directly; only their fixes and clean-ups are the API's.
- **The signing certificate in the message window**: the window shows the subject of the address's signing certificate from
  `listEmailAddressCertificates` (the address, or its domain for a domain-bound certificate), rather than reading a certificate on this
  computer.
- **Attachments already in the attachments folder's root** (Open Dental's older names) are moved under the API's allocated name before a
  message referring to them is saved, since the API takes only its own names.
- **Unchanged opt-outs save when the API is down**: Edit Patient's OK with the Exclude from box unchanged does not need the API; a change does.
- **The link's lifetime** (`Comm.Email.UnsubscribeLinkDays`) is a constant of the catalog, which the settings windows do not list.

What the [trial](../specs/api-trial.md) found different, row by row: [MA-ROUTE-EMAIL](MA-ROUTE-EMAIL.md).

## Tests

- `OpenPmsApiTests`, `EmailApiTests` against the stand-in e-mail API (`FakeEmailApi`, served by `FakeApiServer`): the operations listed,
  the mapping, attachment names, save, read, patient and delete in order, If-Match, sending per purpose (signed, Direct, refused by the mail
  service, the windows' refusals, no address), delete before a date, the recipients' check in chunks of a thousand with reasons, the
  browser and device-code sign-in, the certificate import's dry run and replace question, the file limits, and the opt-outs (the box, only
  changed modes with If-Match, 412, the API down, Statements refused, `Upsert` refused). `ApiAreaTests` and `ApiSettingsTests`: the areas
  of this build need their features and are never direct. `ApiSettingsCatalogTests`: the unsubscribe page is a text row of the Email
  group; the constant is not a row.
- `VendorDirectTests`, `LibraryUpdateTests` (Direct and certificates), `M2RECURTests` (the failure e-mail without the opt-out),
  `BDBMTests`, `BAUDITTests`, `M2AUDITTests` and `UnitTests` run in the direct mode; the source checks follow the windows' new calls.
- `S0FTests`: Edit Email Address's authentication box with the password state beside the box.

## Gallery

`G-OS-EMAIL`: Edit Email Address (Password, Gmail), Email Addresses, Register Certificate, Setup > CRM with the unsubscribe page, before
and after, and Patients Not E-mailed (after only), at 100% and 150% (`tests/UiRefreshTests/OsEmailGallery.cs`,
`tests/OpenPmsApiTests/OsEmailCrmGallery.cs`). Approved by the owner (2026-12-12, "Approve email"; the after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
