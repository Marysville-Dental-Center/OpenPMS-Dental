# Three settings made to work

> **Status:** designed 2026-12-24. The program's part is built ([port note](../port-notes/THREE-SETTINGS.md)): Show Site with its step, the message and the greyed box of the text, the payment plan box hidden. The text itself waits
> for the API, the signing of payment plans for its own design. Owner, 2026-12-24, on three settings of Preferences that are saved and that nothing reads: "Make them work"
> ([owner-questions.md](../decisions/owner-questions.md)). The four choices are answered (section 5).

They are bug 14 of [api-preferences.md](api-preferences.md) (section 6). All three are off in a new database, are changed with the `Setup` permission, and hold for the whole practice.

| Setting | Where | What it will do | Built in |
|---|---|---|---|
| `TitleBarShowSite` | Main Window, title bar | The site shows in the main window's title only when the box is on | the program |
| `TextOptOutSendNotification` | Family - General | One text confirms it when staff turn a patient's texts off | the OpenPMS API; the program shows what came of it |
| `PayPlanSaveSignedToPdf` | Account - Payments | A payment plan signed away from the desk is filed as a PDF | the OpenPMS API, with the signing itself, which does not exist yet |

Sources for Open Dental's behaviour: its public manual and release notes, read on 2026-12-24, and the 24.3 code this program comes from. Nothing later than 24.3.63 was looked at but the public pages.

## 1. Show Site

### What there was

- **Open Dental.** The [Site List page](https://www.opendental.com/manual/sites.html) says Show Site, in Preferences, shows the patient's site in the main title bar, and that sites exist only with Public Health on
  (Show Features). When the setting came and what it does for a patient without a site was not found.
- **The program.** `PatientL.GetMainTitle` and `GetMainTitleSamePat` add " - " and the site's description for **every** patient who has a site. They ask neither the box nor whether public health is on. The 24.3 code
  did the same. So today the box can only be wrong in one direction: off, and the site shows all the same.

### What it does

The site shows when all three hold: the box is on, public health is on (`EasyHidePublicHealth` off), and the patient has a site with a description. Then the title is as today: clinic, user, patient, specialty,
number or birth date, **site**, update countdown.

| Case | The title |
|---|---|
| Box on, public health on, patient with a site | " - " and the site's description |
| Box off | no site |
| Public health off, whatever the box | no site: it is hidden in Edit Patient too |
| No site, a site that is gone, or one without a description | nothing, and no lone " - " |
| No patient selected | as today |
| The box or public health is changed | the title is set anew when the preferences are read again, on every computer, without choosing the patient again |

- One function decides it for both titles, so the countdown cannot bring the site back.
- **Words:** the box keeps "Show Site (public health must also be turned on)". **Permissions, log:** nothing new. **Clinics:** the clinic's part of the title is separate; the site shows with or without clinics.
- **The API:** nothing. The site's name comes from the site list the program already holds.
- **When a practice takes the version:** the box is off by default, and a practice that sees its sites today would lose them without having changed anything. That is choice 1. If the answer is yes, a fork step (SQL, safe to
  run twice because it runs only where its level is not recorded, like `2026122210`) sets the box on where public health is on and a patient who is not deleted has a site. A practice with public health off no longer
  sees a site in the title; the release notes say so.
- **Tests:** the table above as a unit test of the function; both titles give the same text; the step on databases with and without sites and public health; the step changes nothing on a new database.
- **Stays out:** the site in other windows' titles; a site's short name.

## 2. The text when Text OK goes from Yes to No

### May a text go after somebody said No?

Yes, one, and only to confirm it. United States rules, [47 CFR 64.1200(a)(12)](https://www.law.cornell.edu/cfr/text/47/64.1200): a one-time text that confirms the request is allowed when it only confirms it and holds
nothing promotional; sent within five minutes it is presumed covered by the consent the patient had, and later the sender must show that the delay was reasonable. Summaries of the wireless industry's
messaging principles say the same: name the sender, confirm once, then stop (the principles themselves were not read). This is the design's reading, not legal advice; the setting is off until the practice turns it on.

From this come the four rules: **one text, at once or never, nothing in it but the confirmation, never beside another confirmation.**

### What there is

- **Open Dental.** The [Edit Patient page](https://www.opendental.com/manual/patientedit.html) says the setting sends an opt-out message **automatically** when Text OK goes from Yes to No. The words, the hours, and which
  windows count were not found. In the 24.3 code Edit Patient **asked** first ("Patient has opted out of texting. Would you like to send an opt out notification message?"), for a patient with a mobile number who went
  from Yes, not from blank, to No, and took the words from Open Dental's servers. This program removed it with the eServices.
- **The program.** Staff turn Text OK to No in Edit Patient; "Same for entire family" copies the mobile number and Text OK to the family. The program sends no text itself ([crm.md](crm.md), section 14).
- **The API.** It is the only sender. Its ordinary send refuses a number when any chart with it says No (`no_text_consent`) or it replied STOP (`opted_out`); so No on one chart stops the number for the whole family.
  A texted STOP is recorded, sets No on every chart with the number, files a staff task, and is **already answered** by the API, once: "<practice>: you will no longer receive texts from us. Reply START to resubscribe."
  A texted START is recorded whatever came before it, a STOP or not, and turns Text OK to Yes on **every** chart with that mobile number, also a family member's whom staff had set to No separately. It is answered once, and
  staff get a task that says so. That is how START works today, and this design does not change it.

### Who changed it decides

| The change | A text? | Why |
|---|---|---|
| Staff save Edit Patient, Yes to No (`savePatientEdit`) | **Yes, one** | the patient asked at the desk or on the phone, and has nothing in writing |
| The same, with "Same for entire family" | one, not one for each person | the box copies the mobile number too, so it is one number. Only the patient's own change from Yes to No counts: when it only changes a member, no text goes |
| Staff record "Asked not to be texted?" in Calls and Texts (`createCommOptOut`, source Staff), and a chart with the number said Yes | **Yes, one** | the same request, kept in another place |
| Any other staff save through the API that sets Yes to No (`updatePatient` for a signed-in member of staff) | Yes, one | the rule is the API's, not one window's |
| A texted STOP, or an opt-out the provider reports | no | it is confirmed already |
| The patient, in the portal or on a registration form | no | the page they saved it on says it |
| Unknown to No | no | the setting is about Yes to No |
| Merging charts, a clone's copy, an import, HL7, Database Maintenance | no | nobody asked for anything |
| The patient is deceased, or is made deceased, or the chart is deleted, in the same save | no | the family must not get it |

### When it goes

**Before the save** the API reads what the save itself is about to change: whether a chart with the number said No already, and whether the number is on the STOP list (`createCommOptOut` puts it there itself, and a
family copy sets several charts). Read afterwards, both would always say that the texts had stopped. **After the save is stored**, in the same call, one text goes if all of these hold, and otherwise never, not even later:

1. The setting is on. Before the save no chart with the number said No, and the number was not on the STOP list: otherwise its texts had stopped already.
2. The number can take texts and is the number the chart had before the save. A new number never got texts, so it gets no farewell.
3. The number got no such text earlier the same day: neither this confirmation (a box clicked back and forth gives one text) nor the API's answer to a STOP or START it texted.
4. Sending is on (`workflow/sending`), the test list allows the number, the daily limit is not reached.
5. It is outside the quiet hours of the workflow calendar (`workflow/calendar`), not the other quiet hours the API keeps. That calendar is the practice's; there is none by clinic.
6. Right before sending the API looks again: no STOP or START was texted from the number since the change, by the STOP list and by the number's own texts. If one was, nothing goes: it has its own answer.
7. No more than five minutes have passed since the change. Its time is kept with the request, so when the same request comes again after a stop or a lost answer, it is sent only within the five minutes, and is
   "too late" after them.
8. All of this could be read. When the API cannot tell, it does not send.

The text passes the one check it exists to pass, the chart's No, and no other. **In the quiet hours it is not kept for the morning:** by then the five minutes are long over and the patient hears from a practice they
asked to stay silent.

**A slow text service does not hold up the save.** The save waits a few seconds at most, then answers `Unknown`; the text goes on by itself, and the patient's conversation shows what became of it. It is not sent a second
time.

A patient who answers our text with STOP is answered once, as today: that is their own new request. One who answers START gets texts again, by the rule above, also when they never sent STOP (a test holds it).

### The words

- **The patient:** the same words as the answer to STOP, from the same place in the API, so there is one confirmation and not two kinds. They name the practice and nobody else, because a mobile number may be shared.
- **The box:** "Text the patient once to confirm it when staff change 'Text OK' from 'Yes' to 'No'". Its tool tip: "Not in the quiet hours, and not when the patient texted STOP, which is confirmed already."
- **Staff, after Save:** nothing when it went, or when none was due (`NotDue`: the setting is off, the texts had stopped already, the number is new, a text of condition 3 went, or a STOP or START came meanwhile). Otherwise a
  message. The save stands in every case.

| What came of it | The words |
|---|---|
| `NotSent` or `Failed` | "Texts are off for this patient. The text that confirms it was not sent: <reason>." |
| ... in the quiet hours | "it is outside the hours for texts" |
| ... sending is stopped | "texts are stopped for the practice" |
| ... the test list | "only the test numbers can be texted now" |
| ... the daily limit | "the practice has sent the most texts it sends in a day" |
| ... the number | "the number cannot take texts" |
| ... more than five minutes | "it is too late, more than five minutes after the change" |
| ... anything the API could not check (one reason for all) | "Open PMS could not check whether a text may go" |
| ... `Failed`, refused | "the text service refused it" |
| ... `Failed`, not reached | "the text service could not be reached" |
| ... a reason this version of the program does not know | "Texts are off for this patient. The text that confirms it was not sent." |
| `Unknown` | "Texts are off for this patient. The text that confirms it was handed over, but the text service has not answered yet. The patient's texts show whether it went. Do not send another." |

### The API's part, permissions, the log

- **One function of its own** sends this text. Its words are fixed in the API and no request can bring a body, so nothing else can ever pass a chart's No by this way. Only the three saves call it: `savePatientEdit`,
  `updatePatient` and `createCommOptOut`. It runs every check of the ordinary send but the chart's No: the test list, the sending switch, the STOP list, a STOP in the
  number's own texts, the quiet hours, the daily limit. The STOP list counts as it was before the save, and with what was texted since: the entry `createCommOptOut` makes itself does not stop its own text.
- The answer of the three saves has `OptOutText` (specified at `ecfd239`; feature `OptOutText` on `/comm/optouts`): `State` (`NotDue`, `Sent`, `Failed`, `Unknown`, `NotSent`), `Reason`, `TextNum`. The program sends nothing and asks nothing. The API reads the setting from the
  practice's preferences.
- **Once:** the text's key is made from the number and the day, so a repeated save, or two members of staff at once, gives one. The answers to a texted STOP and START of that day count too (condition 3).
  A text the provider refused counts as well: a second change on the same day does not try again.
- **Permissions:** `PatientEdit` to change Text OK (or `TextMessageSend` for the opt-out), as today. None for the text: the person decides that texts are off, the practice's setting decides that it is confirmed.
- **The log:** the Text OK line as today, and "Text confirming that texts are off: sent.", "not sent (<reason>)." or "no answer yet." under the same user, for the patient. The text is in the patient's conversation with the
  purpose `OptOutConfirmation`, as the practice's automatic text, so it counts as no reply by staff. Service logs carry IDs only.
- **Clinics:** nothing goes by clinic: the quiet hours are the practice's (condition 5), and the line is the practice's line for texts.
- **Without the API**, or with one that does not list the feature, nothing can be sent: the box is greyed, with the tool tip "Needs the OpenPMS API." It ships with a release in which the patients area runs through the API.

### Tests and what stays out

- **API tests:** each row of the first table; each condition by itself; two charts with one number; a family copy, and `createCommOptOut`, which are due although the save itself sets the No and the STOP list; a STOP and a
  START texted between the save and the text; a texted STOP or START answered earlier the same day; the same request twice, within five minutes (one text) and after them (none, "too late"); a text service that answers
  late (`Unknown` within seconds, one text); START after a No by staff; in the quiet hours nothing goes then **and nothing in the morning**; no request can change the words; the words hold no patient's name.
- **Program tests:** the message for each reason and for `Unknown`, none for `NotDue` and `Sent`; a save whose text failed is a saved save; the box greyed without the API.
- **Stays out:** a text when Text OK becomes Yes; what START does to the other charts with the number; an e-mail instead; other languages than the answer to STOP has; words a practice writes itself; the outside programs a practice
  links for texting.

## 3. Signed payment plans as PDF

### What there is

- **Open Dental.** On its tablet app staff show the patient a payment plan and the patient signs it ([eClipboard: Payment Plans](https://www.opendental.com/manual/eclipboardpaymentplans.html)). With this setting on, the
  signed plan is saved to the Imaging module; it came with [21.3](https://www.opendental.com/site/version21_3.html). The PDF goes to the image category marked
  [Payment Plans](https://www.opendental.com/manual/definitionsimagecat.html), one category only. What happens when saving fails was not found.
- **Where a payment plan is signed here, today:**

| Where | Today | The PDF today |
|---|---|---|
| The desk: Sign & Print in the payment plan's window, with a mouse or a signature pad | works | **always** filed when the plan is new or its signature changed, whatever the setting: "PPArchive", its number and the date, in the first shown category marked Payment Plans, else the first category |
| A tablet in the office | **not possible.** Forms and treatment plans can be signed; the tablet app this setting was for is gone | none |
| The patient portal | **not possible.** Treatment plans can be signed (`signPatientMeTreatmentPlan`), payment plans cannot | none |

So reading the setting changes nothing by itself: what it speaks of, a plan signed away from the desk, does not exist. Making it work means building that signing. This is choice 3.

### What the setting does once patients can sign

| Case | What happens |
|---|---|
| Signed on a tablet or in the portal, box on | the API stores the signature, makes the PDF from the plan's sheet with the signature on it, and files it for the plan's patient |
| The same, box off | the signature is on the plan; no PDF |
| Signed at the desk | as today, always filed, box or no box. The box never spoke of the desk, and nothing is taken away |
| The plan is opened, printed or saved at the desk after a tablet signature | no second PDF: the desk files one only when the signature changed there, and this stays so |
| The same signing sent twice | one signature, one PDF |
| Signed again after the terms changed | a new PDF; the earlier one stays, it shows what was signed then |
| The box is turned on later | from then on; nothing is made for older signatures |
| The PDF cannot be made or stored | the signature stands. The API tries again, then raises an alert that names the patient and the plan: "The signed payment plan could not be saved as a PDF. Open the plan and print it." |

- **The category:** the first shown one marked Payment Plans, else the first shown one: the desk's rule, now written once, in the API, for both. One category, one copy.
- **The name** is the desk's. The document says it was signed on a tablet or in the portal in its note, not in its name.
- **The box's words:** "Save payment plans signed on a tablet or in the patient portal as PDF". The present words name products this program does not have.
- **Permissions:** the patient signs with their own sign-in; staff need nothing for the filing. Who sees the PDF is the image category's matter.
- **The log:** `PayPlanEdit`, "Payment Plan signed." with "on a tablet" or "in the portal", and the image's own line. Numbers only.
- **Clinics:** the setting is the practice's; the sheet is the plan's own, as at the desk.

### What the signing needs (its own design, if the answer is yes)

- **Who:** the plan's guarantor, an adult: the person who owes the money, who may not be the patient. A family member cannot sign it for them.
- **What:** only a plan staff released for signing, from a button in the payment plan's window; not closed, saved, with its charges. The patient sees the whole printed plan: amount, rate, dates, total. A change by
  staff meanwhile refuses the signature (`plan_changed`), and nothing on the page can be changed.
- **How:** `listPatientMePayPlans` and `signPatientMePayPlan` in the API beside the treatment plan's, sealing the signature as `signPayPlan` does ([api-ledger.md](api-ledger.md), 4.20), so the desk shows it as valid.
  The page is the patient portal's. An API operation makes the sheet's PDF; the desk's sheet and the API's must show the same terms.
- It comes after the ledger area runs through the API, which brings `signPayPlan`.

Until then the box is **not shown**: a box that does nothing leads staff to believe that copies are kept. Its stored value stays, and counts when the box is back.

### Tests and what stays out

- **Tests:** each row of the table above; the category rule with none, one, two and only hidden categories; the PDF's terms against the plan; a guarantor who is not the patient; a family member refused; the desk's
  filing unchanged with the box on and off.
- **Stays out:** the setting for treatment plans, which works; insurance payment plans, which nobody signs; e-mailing the PDF to the patient.

## 4. Order

1. Show Site, with its step, and the payment plan box hidden: one small package of the program.
2. The text: first the API specification, then the API, then the program's message and box, with the patients area.
3. Signing payment plans: a design of its own, after the ledger area.

Each part updates [api-preferences.md](api-preferences.md) (4.3 and bug 14), its table, the release notes and the how-to it changes. Pictures of the three pages come with the packages.

## 5. The owner's choices

All four answered on 2026-12-24, each as recommended: 1 "Yes, tick it for them", 2 "By itself", 3 "Yes, later", 4 "Tablet and at home".

1. **The site in the title bar.** It shows today for every patient who has one, although the box is off. Once the box counts, it would vanish.
   A, turn the box on once for practices that use public health and sites, so that nobody loses it **(recommended)**; B, leave the box off, and each practice turns it on.
2. **The confirmation text.** A, it goes by itself when staff save the No, as the box says **(recommended)**; B, Open PMS asks staff each time. B needs the staff's answer as a field of its own in the save.
3. **Payment plans signed on a tablet or in the portal.** Nobody can sign one there today, so the box has nothing to save. A, build that signing, after the ledger is on the API, and hide the box until then
   **(recommended)**; B, do not build it, and take the box away for good.
4. **If 3 is A, where may it be signed?** A, on the office's tablet and at home in the portal, as treatment plans are **(recommended)**; B, only in the office, with staff there.
