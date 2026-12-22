# Orders, documents and recorded visits (SCRIBE-6, SCRIBE-7, SCRIBE-8)

Status (2026-12-22): **SCRIBE-7 (documents, section 2) is built** ([port note](../port-notes/SCRIBE-7.md)); SCRIBE-8 (recorded
visits, section 3) is built ([port note](../port-notes/SCRIBE-8.md)), not yet tried at a real consultation; SCRIBE-6 (orders, section 1)
is built ([port note](../port-notes/SCRIBE-6.md); gallery approved by the owner on 2026-12-22, with those of the other two), not yet tried with a real voice or language model. The detailed design of the last three packages of [scribing.md](scribing.md) (sections 1, 7, 8.7 and 9). The owner, 2026-12-21, asked whether to stop for a trial: "No. keep building and finish all milestones". They follow
[SCRIBE-1](scribe-1-dictation.md) and [perio, observations, treatment](scribe-structured-entry.md), whose recorder, Dictation window,
drafts, marks and Dictation tab they use.

**One rule for all three: a draft fills a window the program already has, and that window's own Save saves it.** No draft writes to the
database, sends anything or prints anything by itself. What the program needs and the draft does not have stays empty in that window and is
asked about there.

## 1. Orders: next steps, lab slips, medical history (SCRIBE-6)

**Where.** On the Chart's Dictation tab, **Dictate** is a drop-down: Treatment, Exam, Next Steps, Lab Case, Medical History. The same kinds start from the
window they fill: **Dictate** in Edit Lab Case and Medical.

Each records whole (as treatment does), makes a job of its kind and asks for that kind's draft when the text arrives. The lines go into the
Dictation tab's list with their quotes, marks and questions, and **Open** on a line opens its window filled in.

| Kind | Opens | Filled in | Left to staff |
|---|---|---|---|
| Next step: an appointment | A new planned appointment for the patient (the Chart's own way), with the planned procedures whose codes, and teeth when it names them, the step names attached | The note, "when" in the words said ("in two weeks"), the provider | The time, the length, the operatory; the schedule |
| Next step: a task | A new task | Its text with the patient attached | The list it goes to (the user's last one is offered) |
| Next step: a referral | The patient's referrals, a new "referred to" | The note | Which referral source: chosen from the practice's list, offered when its name was said |
| Lab case | Edit Lab Case, new, attached to the visit's appointment | Instructions, written from restoration, teeth, material and shade; the due date when it is a date or can be counted from the day it was dictated ("in ten days": shown with the date it makes) | The laboratory, when more than one could be meant |
| Medical history | Medical, on the tab of the flag | Nothing: the flag's words are shown beside the list | Adding, changing or ending an allergy, medication or problem |

- **Allergies, medications and problems are never entered by the program.** For a medical history flag the window opens beside the words,
  and staff enter it.
- **No prescriptions by voice** (owner, 2026-12-21: "No voice prescriptions"; until then a draft from the practice's own templates). A
  prescription that is said is listed as said, with no **Open**: "Prescriptions are not dictated: use New Rx."
- **Done** marks a line when its window was saved. The job is accepted when every line is done or taken away; what was said and rests on no line is one of them, listed as said.

## 2. Documents: claim narratives, referral letters, the visit's summary (SCRIBE-7)

Nothing is recorded. The user chooses what the document is written from, the program puts those texts together, and the API writes the draft
(a `Document` job).

| Document | Started from | Written from (chosen, all ticked at first) | Goes to |
|---|---|---|---|
| **Claim narrative** | **Write Narrative...** beside the claim's note, in Edit Claim | The notes and findings of the claim's procedures, their teeth, surfaces and dates; perio readings of those teeth when the claim has perio codes | The claim's note, within the length a claim allows (shown as it is typed); or a narrative attached as a text file when it is longer |
| **Referral letter** | **Write Letter...** in the patient's referrals, on a "referred to" | The visit's notes, the findings and planned treatment of the teeth referred | A letter opened in the program's own letter or sheet, to print, e-mail or file in Images as today |
| **After-visit summary** | **Visit Summary...** on the Chart's toolbar menu and Edit Appointment | The visit's completed procedures and notes, what is planned next, the next appointment, aftercare for the completed procedures | A page in plain language to print, e-mail through the program's e-mail window or file in Images |

- **Only when asked** (owner, 2026-12-21: "Draft only when asked"): no document is drafted by itself.
- **The window** (one for the three; one for each claim, referral and visit): on the left what it is written from, on the right the draft, editable, each
  paragraph with its source; the sentences of a paragraph whose words are not found in the sources are marked "Not found in the notes: check" until each is
  confirmed, taken out or written anew. **Write Again**, with one line of what to change.
- **Names** are put in by the program after the draft comes back: the draft has places for them ("[patient name]", "[doctor]", "[practice]", "[practice phone]"),
  and the API takes the patient's identifiers out of the sources before they are sent (scribing.md, section 7). What it writes in their place ("[patient]", or what it was: "[birth date]") is
  never filled in by the program, since it can stand for anyone of that name or for a number: a document with anything left in brackets is not used.
- **Aftercare is drafted by the model** (owner, 2026-12-21: "Let the AI write it"; not only the practice's own text), for the procedures
  completed at the visit. It does not come from the notes, so the API marks those paragraphs, and the window shows them apart under
  "Aftercare: general advice, not from the visit's notes. Read it before it goes out." with a tick of its own: the summary cannot be
  printed, sent or filed while it is there unticked. It names no drug, dose or prescription that is not in the visit's notes, says when to
  call the practice, and can be taken out with one click. The program lists every medicine, dose and time in it, to be confirmed one by one. What the reviewer
  changes in it can be kept as the practice's text for those procedures (**Use This Next Time**), which is then used word for word instead; not while it names a
  medicine, a dose or how long to take one. An API that does not mark general advice (Feature `Aftercare`, section 4) writes no visit summary.
- **Everything is a draft** until a person saves, prints or sends it, by the window's own buttons and permissions.

## 3. Recorded visits (SCRIBE-8)

[scribing.md](scribing.md), section 9, with these particulars:

Built: [port note SCRIBE-8](../port-notes/SCRIBE-8.md), with what differs; how-to: [record a visit](../how-to/record-a-visit.md).

- **Off** until the practice turns it on and has written its consent text and its announcement (`Speech.Ambient.*`), with drafts on: without
  them no note could be written. Setup says that recording laws differ by state and that the texts are the practice's own.
- **Record Visit** on Edit Appointment and the Chart (its toolbar's menu), only for the appointment types chosen and today's appointment.
- **Consent once, announced every time** (owner, 2026-12-21). The patient's last answer is read from the API. None, or given to an older
  text: the window shows the text, **Agreed**, **Declined**, **Not Now**. Declined: no recording is offered for this patient until someone
  with the permission records a new answer, also when the text has changed since. An API that does not answer records no visit. The answer,
  who asked and when are shown in the patient's Medical window's consent line.
- **Recording** starts at once with the announcement on screen to be read aloud, then "Did everyone agree?": **Yes** goes on; **No** stops
  and deletes the recording on the spot, and it was never sent. No answer within 2 minutes (a setting) of the time it takes to read is a No, and so is
  every end before the answer, a computer locked or asleep and a window without its bar included; a recording that a crash left before it is deleted at the next start.
- **While it records** a red bar runs across the top of every window of the program on that computer: "Recording this visit: Jane Sample,
  12:41", **Pause**, **Stop**. It cannot be hidden; where it cannot be shown, and while the computer is locked or asleep, the recording is paused. A second copy of the program on the computer has the bar too, without its buttons, and uses no
  microphone meanwhile. The program's other windows work as usual; the patient's name is that of the recording
  whatever is selected.
- **It stops by itself** when the appointment is set complete, when the time limit comes (60 minutes, warned 5 minutes before), when the
  user logs off, and never goes on into another patient's visit: selecting another patient asks to stop, and pauses it when nobody answers
  for a minute (a setting); Keep Recording holds while that patient stays selected, 5 minutes at most. What was recorded is sent, also when the microphone is disconnected or the disk is full; at log off it stays on the computer
  and is offered at the next start.
- **Stop and delete** is there as long as it records or is not sent, and a decline recorded at another computer does the same.
- **Dictation, voice perio and observations** use the microphone too: while a visit is recorded they pause it and resume it afterwards, with
  the short line to say.
- **One hour is about 115 MB:** it is recorded to the computer first, as a dictation is, and copied in the background once it is over, going on
  where a failure cut it off; the window shows how far. A computer with less than 1 GB free refuses to start.
- **The review** is a window of its own with the note's five sections, beside what was said. Each section is confirmed with its tick, or left out; unverified
  sentences are marked, and a section with one is ticked only for itself; **Add to Note** is there when every section kept is ticked, and
  puts them under their headings into the visit's group note, that of the day it was recorded, whenever it is sent, and never that of the patient's other appointment of that day,
  with the line "Written from a recorded conversation, reviewed by [user]".
- **Codes, teeth and numbers** in it never become chart items.
- **Accepting or throwing away deletes the recording,** as with every dictation; nobody can play it after that.

## 4. What the API needs

Specified (`8a4a1db`) and used ([port note SCRIBE-API](../port-notes/SCRIBE-API.md)), each a Feature on `/speech/jobs`; without one the program works as before it.

**Aftercare in a summary:** `SpeechDraftContext.Aftercare` (true for a `PatientSummary` that may have it) and `Aftercare` on a document's
paragraph (true: general advice, with no quotes and never `Verified`). Feature `Aftercare` on `/speech/jobs`. The program offers Visit Summary once the capabilities list it, and says before that that it needs a newer OpenPMS API.

**The program's own words in brackets** ("[patient name]", "[doctor]", "[practice]", "[practice phone]") are left as they are by the API's redaction, spelled exactly so; it tells the
model to use them where it names the patient, the provider or the practice. A document's `Place` has a `DocumentId`, a random number by which a job whose creation got no answer is
found and thrown away.

When it withholds the aftercare, the reason is among the draft's questions, which the window always shows.

**Play from a passage** (Feature `Segments`): `SpeechJob` has `Segments` (text, start, end), as the transcription service posts them, for the job's reviewers,
removed when it is closed. In the Dictation window a click in the text then plays from that passage, a click in a draft from where its words were said, and the
passage heard is underlined. An API without it: Play starts at the beginning.

**A template's answers by place** (Feature `TemplateAnswers`): each field names its prompt and the responses chosen by their places in the lists sent, and a prompt that takes several
is one prompt. A name taken out of a list then hides nothing. The API makes a template's draft of a `Note` too, so a note is dictated as one and what it becomes is chosen after speaking.

**A change to a document** (Feature `DocumentChange`): `Change`, the line typed for Write Again, and `Previous`, the draft it is about, go beside the source text. Nothing in them counts as found in the notes.

**What was taken out, by kind** (Feature `PlaceholderKinds`): `[patient]` for a name, `[birth date]`, `[phone]`, `[email]`, `[address]`, `[number]`. Each is a blank for a person, never filled by the program.

## 5. Order, tests

SCRIBE-6 after SCRIBE-4 (the Dictation tab's list); SCRIBE-7 after SCRIBE-3; SCRIBE-8 last. Each with the fake API, tests that nothing is
saved, printed or sent without the window's own button, privacy tests (no text in a log; the program sends no identifier it could leave
out), a gallery at 100% and 150%, and a how-to guide. SCRIBE-8 also: every way a recording can end, and that no window can cover or outlive
the bar.
