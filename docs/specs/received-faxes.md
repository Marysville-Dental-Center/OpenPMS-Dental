# Received faxes: open the pages, and file them (FAX-IN)

> **Status: proposed; nothing is built.** For review before any code. Section 6 has the questions for the owner.

## 1. What is missing

A fax that arrives stands in the CRM's **Inbox** with **Why** "Fax", and in its sender's **History**. Staff can mark it handled there, but the program can't show its pages, print them or
keep them with a patient. The OpenPMS API serves all of that already.

## 2. Where it belongs

By [ui-organization.md](ui-organization.md): one home (U1), at the place where comparable work is done (U3), and no window beside one that does the same job (U12).

- **The home is the CRM, where the fax is seen now.** No new module, menu item, toolbar button or count: **Inbox (n)** counts faxes already.
- **Open Fax** joins two strips that are there: the Inbox's, for a row whose reasons include a fax, and the History's in the contact's window, for a fax, where **Play** is for a voicemail. It is
  off for other rows. In the History a double-click on the fax does the same.
- **The pages show in the program's PDF window** (`FormPdfPreview`), which has the viewer and **Print** already. It gets a line at the top (the sender's number, the contact, when it came, how
  many pages) and **File to Patient...**.

## 3. What staff do

1. **Open Fax.** With several faxes of one sender that aren't filed, the newest opens; **Previous** and **Next** go through them.
2. **Print**, when paper is wanted.
3. **File to Patient...** asks for the patient (the contact's, when one is linked), the image category, and a description ("Fax from (555) 555-0188, 1/4/2027"). The PDF is then one of the
   patient's images, and the fax is filed. When every fax of that sender is filed, its row leaves the Inbox by itself.
4. **A fax that belongs to no patient** is closed with **Mark handled**, as now.

## 4. The operations

All are in the specification; none is new.

| Step | Operation | Notes |
|---|---|---|
| Which fax a row is about | `listCommInbox`, `listCommContactTimeline` (read already) | The item's `EventResources` and the entry's `Resource` name it: `/comm/faxes/<number>` |
| Its facts | `getCommFax` | Number, pages, `PatNum`, `IsFiled`, `DocNum`, and the `ETag` for the filing |
| Its pages | `getCommFaxDocument` | A PDF, kept in memory and never in a file of the computer |
| Into the patient's images | `uploadDocumentFile`, then `createDocument` | As every import does; one `FileKey` for the fax, so that a second try makes no second image |
| Filed | `updateCommFax` with `PatNum`, `DocNum` and `IsFiled` | With `If-Match`. It closes the Inbox item |
| A new one arrives | the event `comm.fax.received` | The Inbox reads again, as for a text |

The generated client lacks the three fax operations; they are added with it.

## 5. Rules

- **Permissions:** opening asks for CRM Contacts, as the API does; filing for Image Create too, as every import does. A missing one is named at the click.
- **Filing is two saves.** When the image is stored and the filing gets no answer, the window says that the image is there and offers **File** again; only the second save is repeated.
- **Somebody else filed it meanwhile** (412, or `IsFiled`): the window says so, with the patient it was filed to, and stores nothing.
- **The pages come from outside:** the size is bounded, anything that doesn't begin as a PDF is refused with a reason, and the viewer runs no scripts and follows no links of the document.
- **Logs** carry the fax's number in the list (`FaxNum`) only, never a phone number or a name.
- **Tests:** against the stand-in API, with made-up pages: which rows have Open Fax, the filing once after a lost answer, filed elsewhere, no permission, a file that is no PDF; the layout at 100%
  and 150% with a gallery; a how-to guide.

## 6. Questions for the owner

1. **Sent faxes:** should the program also list the faxes that were sent or failed? Proposed: later, as a **Faxes** tab in the CRM beside Voicemail. A claim's fax shows at the claim already.
2. **Sending a fax** that is no claim (a referral, records for another practice) from the program: proposed as a design of its own.
3. **Who may open a fax:** everybody who sees the CRM's contacts, as the API has it, or a permission of its own, since a fax can hold a whole chart? Proposed: as the API has it.
