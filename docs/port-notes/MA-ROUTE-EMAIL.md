# Port note: MA-ROUTE-EMAIL, what the e-mail area writes and sends differently through the API

The e-mail area goes through the OpenPMS API in every version since it moved ([OS-EMAIL](OS-EMAIL.md)). This note is its part of the [trial](../specs/api-trial.md): each action is done twice, by the program's own code of before the move
and through the API's real service (build `cd5750cf`), and every row, file and sent message is compared (section 4.13 there). What a later build of the service corrects is in its list of known faults (`tests/ApiTrialTests/KnownFaults/`),
and here under "To close" until it is seen corrected.

## Parity

A difference that stays. `tests/ApiTrialTests/Allowed/Email.tsv` names these rows; the trial accepts nothing else. "Lead" is a decision of the lead of the move (2026-12-28); these are in the list that the owner sees before the release.

| # | Save, and its operation | What the program did, and the row it left | Routed | Verdict |
|---|---|---|---|---|
| 1 | A message is refused by the mail service (`sendEmailMessage`) | `emailmessage.FailReason` was the whole exception, with its stack and the paths of the program's source | One sentence with the reason's kind and the mail server's own sentence | DECISION (lead) |
| 2 | One of several recipients of a message that a person writes is refused (`sendEmailMessage`) | When the first one was refused, the others got the message all the same, though it stood there as failed, and a second Send sent it to them again | Nobody gets it when one is refused | BUG |
| 3 | A message in HTML (`sendEmailMessage`) | The source of the HTML went along as the text for who cannot read HTML | The HTML alone | BUG |
| 4 | A message that no window sends fails (`sendEmailMessage`) | `emailmessage.UserNum` was 0 | Who sent it, as with a message that was taken | BUG |
| 5 | A message to several addresses with a semicolon between them (`createEmailMessage`, `sendEmailMessage`) | `emailmessage.ToAddress` "a; b", as it was typed | "a, b": the same addresses, with one separator | DECISION (lead) |
| 6 | A message to something that is no address (`sendEmailMessage`) | It was stored as one whose sending failed | It is refused, stays a draft that can be corrected, and nothing is recorded as sent. The person is told both times | DECISION (lead) |
| 7 | Where a received message is shown is saved in its window (`updateEmailMessage`) | `emailmessage.BodyText` got empty lines at its end that nobody typed | Only where it is shown changes | BUG |
| 8 | A template with files is deleted (`deleteEmailTemplate`) | Its rows in `emailattach` stayed, with the number of a template that is gone | They are deleted. The files stay both times | BUG |
| 9 | Messages, addresses, templates and autographs are saved | Only some windows told the other computers. The Audit Trail had nothing about a changed address or password | The API tells them with each save, and writes a line when an address is added, changed or deleted or gets a password | DECISION (lead) |
| 10 | An address gets a password (`setEmailAddressPassword`) | `emailaddress.EmailPassword` held it, encrypted with a key that every copy of the program has | It is in the service's key store, and the column is empty | OWNER ([decision of 2026-12-12](../decisions/owner-questions.md#the-e-mail-area-in-the-openpms-api-four-answers-2026-12-12): "Yes, new key (Recommended)") |
| 11 | Two people save the same message, or one sends or deletes it while the other saves it (`updateEmailMessage`, `sendEmailMessage`, `deleteEmailMessage`) | Both were done, in whichever order, also when a draft had been sent or deleted in between | The second save is refused, also when the first one was done long before it: the window of a draft saves with the state it was opened with (`ETagOpened`). The person is told, nothing of it is written or sent, what they typed stays in the window, and a new message can take it along. Of a message that was sent or received, the same holds for where it is hidden | DECISION (lead; as [SERVED 30](MA-ROUTE-SERVED.md#parity)) |
| 12 | The connection ends after the whole message and before the mail server's answer (`sendEmailMessage`) | `emailmessage.FailReason` was the exception with its stack | "The mail service did not confirm the message; it may have been sent." | DECISION (lead) |
| 13 | An old message without a type is saved (`updateEmailMessage`) | `emailmessage.MsgType`, which was empty, became "Undefined" | It stays empty. Both are read alike | DECISION (lead) |
| 14 | The mail server may have taken a message: the end of the sending isn't known, or one recipient was refused after another was taken (`sendEmailMessage`) | It stood there as failed, and could be changed and sent again, so that it could go twice | It "May have been sent" (`IsSendInDoubt`). The window says so in place of "Failed to send email.", its text is closed, New Message takes the text along, and Send Again asks first | BUG |
| 15 | A message that may have gone (rows 12 and 14) gets another address or text and is sent again (`sendEmailMessage`) | It went to the other address, and nothing was left of the first one | Its window takes no other address or text, and the service refuses one: it stays as it was, and something else is a new message | DECISION (lead) |
| 16 | A message that the mail service refused is sent again, and goes (`sendEmailMessage`) | It was "Sent", and `emailmessage.FailReason` still had the reason of the first try | `FailReason` is empty | BUG |
| 17 | An old message with `NULL` in an address or the subject, or with a date of zeros, is saved (`updateEmailMessage`) | The whole row was written: `NULL` became an empty text, and `0000-00-00` became `0001-01-01` | They stay as they are. Both are read alike (as [PROC 43](MA-ROUTE-PROC.md)) | DECISION (lead, 2026-12-29) |

A message whose sending failed without such a doubt can be changed and saved, as before; it stays one that failed until it is sent.
When it was a Direct message (its `FailReason` begins with "SentDirect failed with error:", or Direct Messaging was just tried in the window), an ordinary Send asks first, with No as its default:
it would go unencrypted (`FormEmailMessageEdit.IsUnencryptedAllowed`). A draft gets that reason right before its Direct send ("SentDirect failed with error: It was not sent."), because a send that the service refuses, or that gets no answer, records nothing: so it is known when it is
opened again, and so is the new message that is made from one. The send that goes empties it.

The practice's layout around a message to a patient (the owner's decision of 2026-12-14) and the kind of an attached file, which the program always called unknown, are no rows here: the comparison
takes them away, when the layout says all that the message says.

## To close

Both are closed (2026-12-29, read in the service's code):

- **An attachment recorded with a backslash in its name** (`Out\...`, as the program always stored it) keeps its row and its number when the draft is saved and nothing changed: a name with `\` and one with `/` count as the same. A renamed one is a new
  row (`setEmailMessageAttachments`).
- **The signing certificate's name in the message's window** (`listEmailAddressCertificates`) is shown to who may change the setup and to who may send e-mail. Somebody who may only write a draft sees no "Signed by": accepted.

## Not run

Direct messages, TLS, and the sign-ins of Google and Microsoft: the stand-in for the mail server has none of them.

The deletion of a web mail (the permission Web Mail Delete): the inbox lists none, so no window deletes one.
