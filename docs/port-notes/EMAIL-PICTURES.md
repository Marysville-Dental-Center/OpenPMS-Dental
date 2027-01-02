# EMAIL-PICTURES: an e-mail contains only pictures from its own folder; the text of a received message is quoted as text

Date: 2026-12-24. No schema change, no setting, no layout change.

## The pictures of an e-mail that is sent

The pictures of e-mails are kept in the `EmailImages` folder of the A to Z folder; the picture button of the Edit HTML window lists them. `EmailPictures` (`OpenPmsDentalBusiness/Email/EmailPictures.cs`) reads the `src`
of every picture in the HTML that goes out, whoever wrote it (the message, a template, an autograph, the e-mail master template), before `EmailMessages.SendEmail` sends it, through the OpenPMS API or not:

| The `src` | What is sent |
|---|---|
| the name of a picture in the folder, also with folders of its own (`sub\logo.png`), or its full path there, as the program writes it for the preview | the picture |
| such a name that is not there, when the folder has a picture of its last part | that picture |
| a copy in the program's temp folder, where cloud storage puts the pictures | the copy |
| a web address, `data:`, `cid:` | the address as it is written; the program doesn't fetch it |
| a name that is not in the folder | the name as it is written, as before |
| anything else that names a place: a drive, a share, `..`, `file:` | the message is not sent |

- The last kind is decided by its text; the disk is not asked. The message says "A picture in this message is not in the e-mail pictures: logo.png. Insert it with the picture button.", with the file name alone.
- **In the e-mail window** this is said before anything is sent, also for Direct Messaging. A picture that is not in the folder is named too, and the sender decides whether to send the message without it.
- **In a batch** (billing, confirmations) the message that isn't sent is listed with its reason, and the others go on. Recall and confirmation messages are plain text and have no pictures.
- **Two pictures of one file name** in different folders are each sent as themselves. The one directly in `EmailImages` was sent for both.
- A file that is somewhere else is no longer copied into the folder while a message is sent. The picture button's Import puts it there.
- **The OpenPMS API** finds the pictures by their name, so it gets the name in place of the full path (`EmailPictures.ToNames`).

**To see it in a database:** [tools/check_stored_file_names.sql](../../tools/check_stored_file_names.sql) counts the templates, autographs, dunning messages and e-mail settings (disclaimer, master template) with such a
picture, in the rows that end in `(src)`. It only reads and shows no names.

## A received message in a reply or a forward

A reply, a reply to all and a forward quote the received message. All of the quote is text now, the line with the sender's name too: what looks like a tag, a picture, a list, a table or a colour of the Edit HTML window
shows as the characters that were written.

- `MarkupEdit.ToPlainMarkup` turns text into markup that shows exactly the text, with what `TranslateToXhtml` (and the API's translation) already reads as characters: `&` before `<` and `>`, `{{nbsp}}` before a `*` or `#`
  that starts a line, and a zero-width space inside `[[`, `]]`, `{|`, `|}` and `{{nbsp}}`, which have no escape. `PlainMarkupTests` has the table.
- `TranslateToXhtml` compares marks by their characters now, as the API does. A `*` or `#` behind an invisible character (a soft hyphen, for example) at the start of a line no longer starts a list.
- **A received message with pictures** is answered as HTML. Its pictures are attached, as before; the place of an inline picture shows the name of its attachment, `[image001.png]`. It was a picture that did not load.
- A received message with pictures but without a text part is quoted without its tags, as one without pictures already was.
- **Every other message** is answered as plain text, and stays text when it becomes HTML (below).

## Plain text that becomes HTML

A plain message becomes HTML in the Edit HTML window, or at Send when the default autograph is HTML; a plain statement in Billing when the autograph is HTML. All of its text shows as it was typed then
(`ToPlainMarkup`), and only the autograph, or what is added in the window, is HTML. Before, tags and marks in the plain text took effect there. Edit Text gives the plain text back when nothing was added. A body
that is meant to be HTML is a template, or a Billing or dunning message, of the type HTML.

A plain autograph in an HTML body shows as it is written too (`BillingEmailHtml.GetAutographFor`): in the Edit HTML window, at the end of a new HTML message, and in Billing. `Office <office@example.com>` was read as a tag.

## A name filled into an HTML e-mail shows as it is written

The fields of a template (`[NameF]` and the others) are filled in for the kind of the text (`ReplaceTags`, with the `EmailType` of the body):

| The text | The value |
|---|---|
| plain: a plain body, every subject, texts, letters, program links | as it is stored |
| the markup of an HTML body | markup that shows the value (`MarkupEdit.ToPlainMarkupValue`): as `ToPlainMarkup`, with a zero-width space on both sides of each `[ ] { | }`, and after a `!` or `&` at its end; `{{nbsp}}` before a `*` or `#` only where a line or a cell of a table's row starts. Inside a tag, and in the name part of `[[img:...]]`, `[[color:...|` and `[[font:...|`, a line break is a space; quotation marks are `%22` and `%27` in an address (`href`, `src`), and elsewhere the one that would end the attribute is the typographic one. A `<` that begins no mark, and a `>` between quotation marks, end no tag: in `<a title="3 < [NameF]">` and `<a title="3 > [NameF]">` the name stands inside |
| a raw HTML body | encoded for HTML, and `[` as `&#91;` |

- That goes for the templates of the e-mail window and for statements (Billing Defaults and dunning messages). Reminders, confirmations, recalls and the message about a declined card are plain text.
- **A value is never filled in itself.** A first name `[SSN]` stays `[SSN]`; a field that was filled in later put its own value there. The same in texts, postcards, letters and other sheets, eForms, the text slots of
  mounts and program links. `ReplaceTags` marks a value until `ReplaceTags.Finish`, which comes after the last field.
- `[EmailDisclaimer]` is a part of the template, kept in a preference. In an HTML body its marks (`[[color:...]]`, lists, `[[img:...]]`) work, in raw HTML its entities (`&copy;`), and its `<` and `>` show as characters in
  both. The fields that a statement fills in after it (`[PatNum]`, the amounts and others) are filled in within it too. `[PostalAddress]` in it is a value.
- No other field holds a link or markup of its own. `[URL]` is the address of the patient portal, filled in as text, also inside a tag.
- The subject of a statement and a plain statement have the value itself; `<` and `>` had an `&` before them.
- A `$` in a value stays: `$0` in a name was replaced by the field. The same in the postal address of the disclaimer, the title of a linked wiki page, a text parameter of a report and a value typed for a query.
- A plain template inserted over an HTML message makes the message plain again; the HTML from before was sent.
- A saved HTML message whose markup is changed with Edit Text is sent as it is written then, however it was changed (typed, pasted, inserted); the HTML from before was sent.

## Cloud storage

The copy of a picture in the temp folder keeps the picture's name, in a folder of its own (`EmailPictures.MakeTempCopy`), so the OpenPMS API gets that name. It got the random name of the copy, and the picture did not load.

## Tests

`tests/ImagingTests/EmailPicturesDbTests` (reply, reply to all, forward, template, Direct; a picture beside the A to Z folder that the test makes), `tests/LibraryUpdateTests/PlainMarkupTests` (the table; 8,000 random
texts), `tests/OpenPmsApiTests/EmailApiTests` (what the API gets), and `StoredFileNameDbTests` for the database check. The fields: `PlainMarkupTests` (the table of the values; 4,000 random
values in ten templates), `tests/M2DUNTests/DunningEmailRenderTests` (statements, their autograph) and `tests/LibWebTests` (`EmailPreviewTemplateTests`; `EmailWindowStepsTests`: Edit HTML, Edit Text, a template, the
autograph and the question before Send in the window itself).
