# A deleted ERA can be fetched again (ERA-AGAIN)

An ERA that staff deleted by mistake should come back, and staff should know before they delete one that still matters. Status: **built, for the OpenPMS API that comes
with Open PMS 1.1.** With an older one the window Deleted ERAs says so.

## 1. The program fetched the file (Legacy Open Dental claims is on)

Staff put the file from the archive folder (`Archive_<year>` in the clearinghouse's Report Path) back into the Report Path and click **Get Reports**.

**What stopped it** was in the API. The program remembers no file: it hands in each one it finds (`LegacyReports.ImportFiles`), and archives it once the API has answered.

| | What it knew | What staff saw |
|---|---|---|
| The report's text | The API kept a digest of every X12 report for its clearinghouse, for good, and answered `AlreadyImported` with the numbers of ERAs that were gone | The file went into the archive, no message, no ERA |
| The request's key (`Idempotency-Key`) | The program makes it of the clearinghouse, the file's text and its creation time. A file moved back keeps its time, so for 24 hours the API gave its first answer again without looking | The same |

No control number is compared, and the archive folder stops nothing: a second file of the same name gets a number.

**The cure is the API's alone.** `importLegacyReport` looks whether the ERAs of the file are still there. What was deleted comes in again; of a file with several payments only the deleted ones; what is there never comes in
twice, posted or not. `deleteEra` also forgets the answer kept under the file's key. The program needs no change, and another key made here would be a second cure for the same fault. `LegacyReportsTests.AFilePutInAgain_IsHandedInAgain`
holds the program to its part: the file is handed in each time, and archived each time.

With an older server the file still goes into the archive without its ERA.

## 2. The API fetched the report itself

No file is in anyone's hands. The report is at the API, marked as imported; only its ERA is gone.

**The place: the ERAs window** (Manage, Daily, **ERAs**), where staff look for an ERA and where they deleted it. A button **Deleted ERAs** at the bottom, after **Auto Processed Report**, opens an ordinary window with the
reports that have a deleted ERA, the newest first: Date, Carrier, Check# or EFT Trace#, Amount. **Import Again** stands under the list and acts on the chosen line.

By the rules of [ui-organization.md](ui-organization.md): the action stands at the record it acts on (U5); nothing of Open Dental's moves (U11); deleting and bringing back are one job within one window's reach (U12); the button is always there, and the
window says when the server can't do it (U8). Not in Send Claims' **Get Reports**: that fetches what is new, and a deleted ERA has no line there. Not in Workflow: its lists are of runs, not of payments.

**One list for both of the API's sources.** Staff don't need to know which one a payment came by:

| Source | The lines | Import Again | Rights | Offered when the server lists |
|---|---|---|---|---|
| The server's clearinghouse | `listClearinghouseReports`, `State=Acknowledged`, `Type=Remittance835`, `DeletedEras` above 0 | `acknowledgeClearinghouseReport` with `ImportAgain` true | Claim Send and Insurance Payment Create | `ImportAgain` on `/clearinghouse/reports` |
| A connector | `listClearinghouseConnectors` with `DecidedDays` (at most 90), `DeletedEras` above 0 | `decideClearinghouseConnectorReport` with `Import` | Insurance Payment Create | `ImportAgain` on `/clearinghouse/connectors` |

**What the server then does** is the same for both: it imports the deleted ERAs of the report at once, by itself, and posts them as it posts any other, so automatically where the carrier's ERAs are. One that is there stays as it is. The
answer comes before the import is done, so the window says that the ERA is on its way. The server writes the Audit Trail's line. A source that can't be read doesn't hide the other: its lines are shown, and why the rest is missing.

**Who sees what:** each source by the right that the specification names for its list. Who may see one and not the other sees that one, and a line under the list says what is left out and which right it needs.

`409 report_not_waiting` means that somebody else brought it back meanwhile: the list is read again, and the window says so. The list goes 90 days back, as far
as a connector's does, and the window says so.

| Where | Words |
|---|---|
| The ERAs window's button, and the window's title | Deleted ERAs |
| The button under the list | Import Again |
| Nothing chosen | Please select an ERA first. |
| The question | This brings the ERA back as the payer sent it. If this carrier's ERAs are posted automatically, it is posted too. Don't import it if its payment was entered by hand meanwhile. Import it? |
| Done | The ERA is on its way back. It will be in the list of ERAs in a moment. |
| Over the list | ERAs of the last 90 days that were deleted. Import Again brings back every deleted ERA of a payment file. |
| Somebody else was first | This ERA is back already. |
| An empty list | No ERA was deleted. |
| One source without the right for it | Not listed: ERAs of the clearinghouse connectors (needs Setup). |
| The server lists neither feature | The server can't bring back deleted ERAs yet. It needs a newer version. |
| Legacy Open Dental claims is on, over the list too | ERAs that Open PMS fetched itself come back with their file: put it from the archive folder into the clearinghouse's Report Path and click Get Reports. |

## 3. Before an ERA is deleted

Edit ERA's **Delete** asks "You are about to delete this ERA. Continue?" today. Where a claim of the ERA is still open, it asks once more. Open is every entry of `Message.Claims` in `getEraEdit` whose `Claim` isn't null and whose
`Claim.ClaimStatus` isn't `R`. The place is the same button; no new element.

| Case | Words |
|---|---|
| One or more open claims | Claims of this ERA are still open: (patient and date of service, one a line). Once it is deleted, nobody is reminded that the payer has paid them. Delete it all the same? |
| Under it, when the API fetches the reports | Until it is 90 days old, it can be brought back in the ERAs window, under Deleted ERAs. |
| Under it, when Legacy Open Dental claims is on | It comes back only when its file is imported again from the archive folder. |

At most ten claims are named, then how many more. With an older server the line about coming back is left out.

**No** is the chosen button. An ERA without an open claim is asked about once, as today.
