# The program no longer asks whether there is an API (NO-API-QUESTION)

The owner, 2026-12-31: "CRM tab loads differently than the rest, b/c before we check if API is connected and only show CRM if API is connect. Now API is
required, no need for that any more. Everything should be consistent. Fix everywhere", "in CRM, Have callerID be a different column", and: "Look at this
[broadly], anything that had the API check should be gone now b/c everything is going via the API now".

Version 1.0 works only through the OpenPMS API: a computer without its address does not get past the start, which says so and names the program that sets it. After
a sign-in the question "is there an address?" is therefore always answered with yes. This design takes the question out where a person can notice it, for 1.0.1.
The switches in the code, with the database paths behind them, are the version after: [the plan](one-path-plan.md).

## 1. What changes for a person

| Where | Until 1.0 | Now |
| --- | --- | --- |
| Module bar | The CRM's button came after the sign-in, and the signal lights under it moved down | It is there from the first drawing, as every module's |
| Main toolbar's **Inbox**, **Setup > CRM**, **Communication** in Family and Chart | Came with the CRM's button | There from the first drawing |
| The CRM module while it is loading | A heading, a sentence and a Refresh button in the middle | **Loading...** at the top, after the same moment as in the other modules |
| The CRM module when the server does not answer | Another text, asked again at the CRM's refresh interval | "The CRM cannot be shown now.", why, and that Open PMS keeps trying, as in the other modules; asked again every 5 seconds while the module is on the screen, and at once when it is opened |
| Calls, On a call now, Inbox and Contacts in the CRM | The caller ID stood in the column of the contact's name | A column of its own (section 3) |

Nobody can see the texts about a missing address in 1.0 as it is, so the rest (section 4) changes nothing on the screen: it takes out code and texts that nobody
reaches.

## 2. The CRM module

- **Shown** always. A practice that uses only the basic modules leaves the CRM out with the setting that leaves out Treatment Plan, Imaging and Manage: **Show
  Features > Basic Modules Only**. Its Inbox, Communication and Setup > CRM go with it. There is no setting of the CRM's own.
- **The right** (Communication Contacts) hides nothing, as in every module: the click names the permission that is missing.
- **Module bar.** A hidden button keeps its place, as the others do. The rule that the CRM's took none, and what moved the signal lights, are gone.
- **After another log-on** a user whose last module was the CRM comes back to it when they may open it, as with the other modules.
- **Loading.** The check after the sign-in stays, in the background. While it is under way, and until the first list is there, the module shows the notice that
  the other modules show (`ScreenLoadNotice`): nothing for 150 ms, then "Loading...". Refresh stays at its place at the right end of the tabs and asks at once.
  Later refreshes keep the list on the screen, as before.
- **No answer.** The first line says what cannot be shown, the second why (`ApiException.GetNoticeText`), the third that Open PMS keeps trying. With a list on the
  screen the red line above the tabs says it, as before.
- **The communication part turned off at the server** is no question of an address: the module says it, as before, and is asked again at each refresh.

## 3. Caller and Caller ID

The first column says who it is: the contact's name, else the patient's, else the number. **Caller ID** is the name that the phone company sends with the call, and
nothing else; empty when it sent none.

| List | First column | Caller ID |
| --- | --- | --- |
| On a call now | Caller | new |
| Inbox, Needs attention | Contact | new, after Phone |
| Inbox, Recently closed | Contact | new, after Contact |
| Lead, Patient, ... All | Contact | new, after Phone |
| Calls | Caller | new, after Caller |
| Voicemail | Caller | none: the server sends no caller ID with a voicemail |

- In Calls the number has its own column, so Caller stays empty there for a caller without a name, as before.
- A contact without a name has the number in the first column, and Phone is empty, as before.
- The columns are resized and fitted with a double click as the others (GRID-RESIZE). At the module's usual size (1100 wide) every column shows, at 100% and at
  150%; a longer text ends with "..." and is whole in its tool tip.
- A contact's window, the notice of an incoming call and the messages keep "Caller ID: ..." in their text: they are not lists. The CRM has no export and no print.

## 4. Where the question goes, with nothing to see

The rule for each: the condition and the branch or text for "no address" go; every other condition stays.

- **Menus:** Front Desk PIN and Devices, Dictation, Online Scheduling, Predeterminations, Workflow (Setup, Manage, and the Family module's Workflow history).
- **Scheduling releases:** a planned appointment's tab, the Chart's column and menu, Plan + Release, the Released boxes, the provider's Online Scheduling tab (not
  for a deleted provider, as before).
- **Predeterminations:** Edit Appointment's note, the Treatment Plan's column, the Chart, the schedule, their setup.
- **Claims:** Edit Claim's Delivery, Claims to Send, the payer list, Edit Carrier's line, the question about attachments. That the OpenPMS API is the
  clearinghouse is a setting, and stays a condition.
- **Texts:** HIE Setup, the claim snapshot, Preferences, Scheduled Processes, billing charges and the payment plan projection, program links, dictation, workflow,
  the softphone.
- **Helpers:** the eForms settings, filling an eForm, the Front Desk windows, release defaults, the opt-out text, the payer history and its marks.

## 5. What stays

- The start's question, and the program that sets the address (`OpenPmsDentalDbSettings`).
- The messages when the server does not answer, and the check that its version goes with this program's.
- What depends on a person's rights, on a setting of the practice or of this computer, or on what was set up at the server (credentials of program links, the card
  companies, e-mail, the image store).
- Legacy Open Dental claims ([legacy-claims-sending.md](legacy-claims-sending.md)).
- **"Does the server list this feature?"** The server lists nearly all of them always, so these questions change nothing on the screen today. They keep an
  older server's refusal from showing as an error. They go once the start checks the server's minimum version ([the plan](one-path-plan.md), 1 f).

## 6. Tests

- The module bar has the CRM's button and its place from the start; Basic Modules Only hides it with the other three, and the bar keeps its height.
- The CRM's notice: loading, no answer, not served, no right, shown; the first list read, a failed first read, a refresh that keeps the list.
- Caller and Caller ID of each list, with and without a name, and that all columns fit at 1100.
- A test over the source: `ApiConnection.GetAddress()` is compared with null only in the places that section 5 names.
- The galleries of the CRM before and after, at 100% and 150%.
