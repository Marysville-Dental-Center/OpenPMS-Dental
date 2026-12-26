# Speaking into the chart: perio, observations, treatment (SCRIBE-5, SCRIBE-2, SCRIBE-3, SCRIBE-4)

Status (2026-12-22): sections 1 to 3 (perio) are **built**: the reader ([port note SCRIBE-5](../port-notes/SCRIBE-5.md)) and voice charting in the
Perio Chart ([port note SCRIBE-5b](../port-notes/SCRIBE-5b.md); gallery approved by the owner on 2026-12-21; not yet tried with a real voice, microphone or
transcription computer). Section 5 (drafts) is **built** ([port note SCRIBE-3](../port-notes/SCRIBE-3.md);
not yet tried with a real language model). Section 4 (observations) is **built**: the reading and saving
([port note SCRIBE-2](../port-notes/SCRIBE-2.md)), the Chart's tab and the page Words ([port note SCRIBE-2b](../port-notes/SCRIBE-2b.md); gallery approved by the owner on 2026-12-22; not yet
tried with a real voice, microphone or transcription computer). Section 6 (treatment) and the
endodontic measurements are **built** ([port note SCRIBE-4](../port-notes/SCRIBE-4.md), and its part of the tab, [port note SCRIBE-4b](../port-notes/SCRIBE-4b.md); gallery approved by the owner on 2026-12-22; not yet tried with a real
voice or language model). The detailed design of [scribing.md](scribing.md)'s sections 8.4 to 8.6, in the order the
owner chose: perio, observations, treatment. It follows [SCRIBE-1](scribe-1-dictation.md), whose microphone, buttons, settings and
transcription states it uses.

## 1. Live phrases (perio and observations)

- **Cutting:** the recorder of SCRIBE-1 gives 16 kHz mono samples; `PhraseCutter` ends a phrase after 500 ms of quiet and at the latest at
  4.0 seconds, where it cuts at the quietest moment of the last second. 200 ms before and after are kept. A phrase is at most 131,072 bytes.
  The quiet is measured against the room (a running floor), since suction and handpieces are never silent. The figures are the program's
  (`PhraseCutterOptions`), to be tuned with real voices and made settings of the computer then.
- **Sending:** `transcribeSpeechPhrase`, each with the prompt of its mode, **one at a time from a room**: the service transcribes one phrase
  at a time (1.2 to 1.5 seconds in its own trial), so a second in flight would only wait there. What is said meanwhile waits on the
  workstation, in order; phrases that wait are joined up to the 4 seconds a phrase may be.
- **No answer:** `503 transcriber_offline` or `transcriber_paused` ends the mode at once with its reason. `phrase_timeout` puts "Did not
  catch that" in the place of that phrase, and the mode goes on; three in a row end it. Nothing is guessed for a lost phrase, and what
  comes after it is applied only when it names its tooth (section 3).
- **The mode's own state** is read before it starts: with the host paused or off, it does not start, and says so.
- **Several rooms at once** share one GPU. Measured by the transcription service (2026-12-21; synthetic speech, each room a phrase every 4
  seconds without a pause, a recording being transcribed; seconds from sending to text, median / 90th percentile / slowest): one room 1.1 /
  1.3 / 6.1, two 1.3 / 2.1 / 5.0, three 2.9 / 4.9 / 11.5. Two rooms fit. With three, some phrases pass the 10-second limit and the text fell
  up to 41 seconds behind, so the delay is shown when it passes 3 seconds ("Slow: 4 s behind"), and a phrase timed out is one not caught.

## 2. Reading speech: normalising and the readers

`OpenPmsDentalBusiness/Speech/Readers/`, pure functions with tables of tests; no window, no database.

- **`SpokenDental.Normalize`**: lower case, punctuation away, number words to digits, run-together digits kept apart as said ("445"), and
  the words speech recognition is known to miswrite, only where the grammar allows the right one: "two"/"to" for "tooth" before a number,
  "ammo" for MO, "buckle" for buccal, "for" for four.
- **A reader is a grammar with a state** (which tooth, which side, how many readings are expected). Given a phrase it answers with items,
  each with the words it came from, and the words it could not read. It never fills a gap.
- **The number ambiguity rule:** a phrase that can be read two ways ("ten" as tooth 10, or 1 and 0) is read as the one the state expects;
  when the state expects either, it is not read.

## 3. Perio (SCRIBE-5)

**Start Voice Charting** takes the place of the Listen button of the Perio Chart; the engine is the live phrases, and Windows speech
recognition stays as **Use This Computer's Speech Recognition**, offered when the transcription computer cannot be used, and is all there is
while dictation is off for the practice.

| Said | Does |
|---|---|
| "three two three", "323", "three two" | The next readings, in the exam's auto-advance path (`ContrPerio`'s own) |
| "tooth fourteen", "fourteen facial", "lingual" | Goes there |
| "bleeding", "bleeding mesial", "suppuration", "plaque", "calculus" | On the last reading, or the named place |
| "recession two two one", "mobility one", "furcation two buccal", "MGJ seven six seven" | That row, then back to probing (attached gingiva is calculated by the chart, from MGJ) |
| "skip", "missing" | Skips the tooth (missing is only skipped in the exam; the tooth chart is not changed here) |
| "back", "undo", "repeat", "next tooth", "stop" | The command; "repeat" says the last readings aloud, with the microphone closed meanwhile |

- **Readings** go in threes as a rule, but one or two alone are entered too, and a flag without a place marks the last reading (owner,
  2026-12-21: both "as today"). When a side was begun with fewer than three, a phrase that would run past its end is not entered: "Heard 3 2 3:
  only one place is left on this side". One case is left: a number missed in a side read in parts, then one reading alone for the next
  tooth, which lands on the tooth before. The text cannot tell it from a side read in two parts, so the window highlights that place to be
  checked (`SitesToCheck`; owner, 2026-12-21: "Allow it, highlight the spot").
- **After a phrase that was not caught** the position is not trusted: nothing more is entered until a tooth and its side are named or the
  operator clicks a cell. If the lost phrase may have been "skip", the window shows the teeth marked skipped, and one click or "skipped teeth
  are right" confirms them (owner, 2026-12-21) until another such miss; until then a tooth not yet read must be named. This is the rule that
  keeps readings off the wrong tooth.
- **A setting is no position:** after Triplets, Ging Marg +, the direction or the advance order is changed, or the same exam is loaded again, the tooth and side are named too. Only a cell
  clicked, or a key that moves the cell or changes a value, takes the place of saying them.
- A reading over 9 is highlighted and asked about; over 19 it is not entered. (It was to be said back too; the microphone would hear that as a
  reading, and closing it meanwhile would miss the next tooth.)
- **An exam that is not of today** is asked about before it starts, and another exam selected meanwhile takes nothing said before.
- **The worn Perio button with no exam of today adds it** (owner, 2026-12-21: "Add today's exam by itself"), as the window's **Add** does (its
  permission, provider and skipped teeth), and starts; a tone of its own (the two rising notes and a third above them) and the panel say that it was
  added. It is added once a microphone was found, and once: a second press meanwhile ends the start, and an exam of today made on another computer since
  the window opened is shown and charted in instead. Without the permission, or when it cannot be added, the window asks or says why. It is
  not deleted again when nothing was entered. With an exam of today in the list but an older one selected, it asks, as Start Voice Charting on
  the screen always does.
- **No sound marks a phrase that is not entered** (owner, 2026-12-21: "No beep"): the microphone may hear it and miss the next words. The panel says it. The
  only tones are those of the start, the end and a start that did not happen.
- **It pauses itself after 5 minutes without a reading** (owner, 2026-12-21), so that a microphone forgotten in a room is closed: a setting of the computer in
  **Setup > Chart > Dictation**, This Computer, 1 to 60 minutes or 0 for never, read when charting starts. A button pressed counts as a reading does.
- **Undo** takes out the last phrase as a whole. Every phrase's cells are marked until the next one, so the eye finds them.
- Entry goes through `ContrPerio`'s own methods, so rules, warnings and saving are today's.

## 4. Observations (SCRIBE-2)

**The Dictation tab** in the Chart's lower tabs, after Missing/Primary. It shows when dictation is on for the practice. **Voice Charting**,
**Dictate** (one recording: Treatment, SCRIBE-4; Exam; and the kinds of SCRIBE-6), the list, **Add to Chart**, **Throw Away**.

| Said | Item | Saved as |
|---|---|---|
| "nineteen missing", "missing one, sixteen, seventeen and thirty-two" | Missing teeth | `toothinitial`, as Missing/Primary's button does |
| "existing crown on fourteen", "MO amalgam on three" | Existing work | A procedure of status EO; EC when "done here" is said |
| "root canal on thirty" | Existing work | As above |
| "implant at nineteen" | Existing work, on a missing tooth | As above |
| "watch nineteen occlusal", "fracture on eight", "caries on three mesial" | A finding | Status Cn with the practice's condition code and the words as its note; a line in the visit's note |

- **The words for kinds of work** (crown, PFM, zirconia crown, amalgam, composite, root canal, implant, sealant, veneer, bridge pontic...)
  map to the practice's own codes in **Setup > Chart > Dictation > Words**: every word on one page, with a code for each case a code of that kind
  depends on (the number of surfaces, anterior or posterior, premolar or molar for a root canal, the arch of a denture, a primary or
  permanent tooth). **The page is filled in beforehand** (owner, 2026-12-22: "Can you do a mapping?"), for a person to check and save:
  from what the practice's AutoCodes, procedure buttons and quick buttons answer, and else from the practice's own procedure code list,
  where the code's own description or abbreviation names the kind of work and exactly one code fits the case. Each line says where its code came from, what is not sure
  is marked and what has none is listed first. Until it is saved, only what the buttons and AutoCodes answer without a doubt is used. The
  fork ships no CDT list, and matching looks only at the practice's own texts. Changing the page needs the Setup permission. A kind of
  work still without a code is listed as "No code for 'veneer'" with the procedure code picker; anyone may pick for that item, and
  **Remember**, with the Setup permission, keeps it.
- **A practice's reviewed mapping** can also be applied to its database as a data step, by code, outside the product.
- **A bridge** needs its pontics said ("bridge three to five, pontic on four"); without them its teeth are marked and wait for a person.
  **Its material** is told apart when it is said (owner, 2026-12-22: "Yes, by material"): PFM, ceramic or zirconia, and full metal
  bridges each have their codes for the crowns and the pontic; with none said, the code is asked.
- **An implant or pontic on a tooth not marked missing** is marked and unticked, with a tick box "Also mark #19 missing", never ticked by
  itself (owner, 2026-12-22: "Offer to mark it missing too").
- **A doubted item** is marked and not ticked: one after a phrase that was lost or not understood ("she needs a", "crown on fourteen"), or one whose tooth
  may belong to what was said next. The last words of a phrase wait for the next one, and the tab shows them, until some seconds of quiet.
- **Treatment said here** ("three MO caries, plan composite") is not an observation: it is listed as said, for **Dictate** > **Treatment**.
- **Pending items** are drawn on the tooth chart in the condition's shape at half strength, with a mark in the list for the same tooth; they
  are in no table until added. They are kept in memory for that patient on that computer; leaving the patient asks: Add, Throw Away, or
  Stay.
- **The checks** are those of scribing.md 7.1. A second item for the same tooth, surfaces and kind of work is marked as a repeat (a root canal and a crown
  on one tooth are not); "no, seventeen" or "undo" corrects the last one. An implant or a pontic on a tooth not marked missing is marked, and so is a primary tooth where the
  chart shows the permanent one.
- **Add to Chart** is one action of the Chart's own code per line, under its permissions (the Chart asks for none to enter existing work, a condition or a
  missing tooth), with a line in the security log; a line that fails stays in the list with its reason, and the others are saved. A line the chart got a new mark for
  meanwhile stays too, and one that ticks itself only then waits for the next press. A line a person unticked never ticks itself again.
- **Dictate** > **Exam** makes a `Conditions` job as SCRIBE-1 does; the same reader reads its transcript into the same list.
- **Endodontic measurements** are read the same way from a phrase naming tooth, canal, length and reference point, into a line for the
  visit's note (a procedure's own note is read only, [SCRIBE-4](../port-notes/SCRIBE-4.md)); a tooth not said is asked for.

## 5. Drafts (SCRIBE-3)

Built: [port note SCRIBE-3](../port-notes/SCRIBE-3.md).

- **Show: As Dictated, Summary, Filled Template** in the Dictation window at Ready, for every note. The draft is asked for when first shown.
  What is shown first is the user's own choice (Setup > Chart > Dictation, **Show first**), As Dictated by default; with one of the others each dictation's text is sent by
  itself as soon as it is ready, which is said beside the choice and asked once.
- **Filled Template** fills one of the practice's auto notes, picked with **Choose Template** and remembered for the user. Its prompts are the blanks
  sent, with those of auto notes its responses bring in; Open PMS puts the answers in as composing the auto note does. An answer that is not one of the
  practice's responses is not used: it is shown as a question. A blank nobody spoke about stays, for Edit Auto Note. Open PMS fills Completed Procedures
  itself, and never sends it.
- Offered only when the practice turned drafts on (`Speech.DraftsEnabled`); off, the window is as without them. While one is made it says "Writing the
  summary", and when it fails, the reason; the dictated text is there all the time, and **Add as Dictated** adds it.
- **What is sent** by the program: the draft's kind, the tooth numbering and the auto note's prompts, the same text each time. Never anything of the
  patient's. The API adds the transcript, the patient's identifiers taken out. The answers come back by the places of the prompts and responses
  ([port note SCRIBE-API](../port-notes/SCRIBE-API.md)), with an older API by their texts.
- A sentence or blank with a quote not found is marked, with "Not found in the dictation: check"; so is one the draft is unsure of, and one with something of
  the patient's taken out (`[patient]`, or what it was: `[birth date]`). A click on it shows its words in the dictation, under the draft, and plays them. Changing it clears the mark. **Add to Note**
  with marks left asks once.
- Corrections stay when another text is shown. Accept names the kind (`DraftKind`).
- **Turning drafts on** says in the setting's own window what then leaves the practice, and that it needs an agreement with the provider that covers patient
  information, and what Show first sends by itself; saving it asks once.

## 6. Treatment (SCRIBE-4)

- **Dictate** > **Treatment** (or the button) records whole and makes a job of kind `TreatmentPlan`, or `CompleteProcedure` when started from a
  planned procedure; then `createSpeechDraft` with the practice's lists, and the items of scribing.md 7.1 in the Dictation tab's list.
- **The lists sent:** the practice's codes that are not hidden (number, code, description, area), its priorities and prognoses, the
  condition code, the numbering. Read from the program's caches when a draft is asked for, in the same order each time, so the provider's cache serves them. The API takes
  3000 codes: with more, those on the practice's buttons and in its AutoCodes come first.
- **What is shown per line, how it is ticked and what is asked** is scribing.md 7.1 and 8.6. The program's code, where the practice's
  AutoCodes decide it with all their conditions met, wins over the draft's; the difference is shown.
- **Matching a completed item:** the same code, tooth and surfaces among the patient's TP procedures: one, it is that; several, a question;
  none, but the same tooth and a code of the same AutoCode group, a question naming it; none at all, existing work of the one speaking (Existing Current Provider; owner-questions.md, 2026-12-22), which the line says and which is not ticked by itself.
  Codes of a quadrant, an arch or a range of teeth are compared by those. One picked with another code or surfaces than were said is completed as it is planned, and says so.
- **Once it is a question** which planned procedure was meant, only a person answers it, however the chart changes.
- **On an appointment of another day** the planned procedure is completed with that day's date, as the Chart does it: the line is marked with it.
- **Dictated on another day,** everything is entered with that day, by the Chart's own checks for it: the line names it and waits for a tick, and a person can choose today.
- **A completed line ticks itself** only when its own words say plainly that it was done, name its tooth or area and its surfaces, and name no other work; everything else waits for a person
  ([the list](../port-notes/SCRIBE-4b.md#which-completed-lines-tick-themselves)). Add to Chart is the person's act, and shows the count and the money.
- **Saving, in this order:** existing work, findings, planned, completed; Set Complete last, through the Chart's own, one at a time, so its
  prompts come as today. A line removed, unticked or changed under such a prompt is not saved.
- The provider on every item is the one speaking, also on a procedure planned with another. A list is of one speaker: another's dictation waits until it is dealt with.
- **A tooth, area or surface the words do not name** is marked, also when the quote is found: "on fourteen" with tooth 15, or with 14 and 15.
- **The words** become lines for the visit's note: the program keeps notes in the visit's group note and shows a procedure's own read only. What no line says is listed as said, and the recording is
  deleted only when nothing wanted from it is left, a line the note refused included.

## 7. What is not decided by this design

To be measured in SCRIBE-1 and SCRIBE-5 with real voices before the figures above are fixed: the pause that ends a phrase, the noise floor
in a room with suction, the delay with two rooms, and the error rate of three spoken digits, which decides whether perio readings also need
saying back by default.

## 8. Tests

Each package: the readers' tables (every spoken form, in each tooth numbering, with the known mishearings, and phrases that must not be
read); the order of answers; a lost phrase at every point of an exam, checking that no reading lands on another tooth; the checks and the
saving against a scratch database with a fake API; a gallery at 100% and 150%; a how-to guide. SCRIBE-5 and SCRIBE-2 also run the
transcription service's charting corpus through the readers and report the readings right, wrong and not read; **wrong** is the figure that
matters.
