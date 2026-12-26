# SCRIBE-1: dictation into notes, and the worn microphone

Status (2026-12-21): **built** (port notes [SCRIBE-1](../port-notes/SCRIBE-1.md), [SCRIBE-1b](../port-notes/SCRIBE-1b.md),
[SCRIBE-1c](../port-notes/SCRIBE-1c.md), [SCRIBE-1d](../port-notes/SCRIBE-1d.md); gallery G-SCRIBE-1 approved by the owner
on 2026-12-21; not yet tried with a real microphone, button device or API) (owner, 2026-12-21: "yes, write up all designs and start working on the program side"). The
detailed design of [scribing.md](scribing.md)'s sections 8.1 to 8.3 and 8.8. The structured part (perio, observations, treatment) is
[scribe-structured-entry.md](scribe-structured-entry.md).

## 1. What staff get

- **Dictate**, a button beside the note of Group Note and Append Note, and an item of the right-click menu where a group note is typed in its row
  of the Chart's Progress Notes. In Edit Procedure it opens the visit's group note and records into it (section 4).
- One small window, **Dictation**, that records, waits and shows the text to check, and puts it into the note.
- **My dictations**: the button **Dictations (n)** on the main toolbar and its window, called Dictations on the screen.
- **Setup > Chart > Dictation**.
- A microphone and a button device each provider wears.

It is all off until the practice turns dictation on (`Speech.Enabled`) and names the dictation folder (`Speech.DictationFolder`).

## 2. The Dictation window

**One window instead of a bar and a panel.** The three note windows have no room left at 150% for a bar at the bottom and a review panel,
and a worn microphone's button can be pressed with no note window open. So both are one ordinary window, not modal, owned by the window
dictation was started from, and placed beside it where the screen has room (below it, else over its lower part, never over its note box).
The same window serves every place that takes dictation, now and later.

| State | It shows | Buttons |
|---|---|---|
| **Recording** | A red dot, the time, the level; "Jane Sample, Procedure note, #3 D2392"; "Speaking: Dr. Provider" | **Pause** (Resume), **Stop and Send** (default), **Cancel** |
| **Sending** | "Saving the recording" | |
| **Waiting** | "Transcribing. This can take a few seconds.", or why it waits (section 6), and "You can close this window. The dictation then waits for you in Dictations, on the main toolbar." | **Close** |
| **Interrupted** | "The microphone was disconnected. Send what was recorded?", or that the rest could not be saved (a full disk: what was said until then is whole) | **Send**, after a full disk **Dictate Again** too; **Throw Away** |
| **Ready** | The text, which can be corrected; the length and time; unread text is never cut | **Add to Note** (default), **Play** (Stop), **Dictate Again**, **Throw Away** |
| **Failed** | The reason in words (section 6) | **Retry** or **Dictate Again**, by reason; **Throw Away** |

- **Esc** does what closing does, never Cancel or Throw Away. Closing while recording asks: Send, Throw Away, Keep Recording. Throw Away asks, and
  so does Cancel once 10 seconds are recorded. Questions are asked in this window. Cancel and Throw Away stand alone at the left.
- **A corrected text is not lost without a word.** Closing at Ready with corrections that are not in the note asks: Add to Note (or Copy Text),
  Close Without the Changes, Go Back; Dictate Again asks too. When the dictation is added or thrown away on another computer meanwhile, the
  corrected text stays on the screen with Copy Text.
- **Speaking is using the program.** While it records, is not paused and hears sound above the floor, the automatic log-off waits, as for a key or
  the mouse, and so does a worn button's press; each minute one call to the API is made as the user's own, so its session does not end by
  idleness. A paused or silent recording holds nothing up. A log-off that does end a recording plays the "ended" tone; the recording is kept on
  the computer, and a corrected text in memory (never on the disk), for the same user, until the program closes.
- **The note's Save** waits while its dictation is recorded, and while a text is there that is not in the note yet: "This text is not in the note
  yet. Add it, or close this window to leave it in Dictations." Closing the note waits only for a recording or a corrected text.
- **Add to Note** puts the text at the note box's cursor with a space or a line before it as the text there needs, moves the focus to the
  note, and closes the Dictation window. Undo (Ctrl+Z) takes it out again.
- **The job is accepted when the note is saved**, by the note window's own Save. It is remembered with the note box until then. When the
  note window closes without saving, or the text was taken out of the note again before it was saved, the job stays Ready in My dictations.
- **Accept fails** (the API is down at that moment): the note is saved all the same; the accept is tried again while the program runs and at
  the next start by the same user on that computer (a file in the user's local application data holds job numbers only).
- **Play** plays the file from the dictation folder, which lets only the person who made it read it ([scribing.md](scribing.md), section 10): for
  anyone else reviewing it the button is greyed and says so. The program checks its SHA-256 against the job's first, opens it so that it can
  be deleted meanwhile (`FileShare.Delete`), and closes it
  before the job is accepted or discarded: the service cannot delete a file held open. A click in the text plays from
  that passage, and the passage heard is underlined, with an API that gives the passages' times (Feature `Segments`;
  [port note SCRIBE-API](../port-notes/SCRIBE-API.md)); with an older one, and in words that were not dictated so, a click plays nothing.
- One Dictation window at a time on a computer. **Dictate** pressed elsewhere while one records, or while its text was corrected and is not in the
  note, asks to finish it first; else the window closes and its dictation stays in My dictations. **Dictate** pressed again in the same note
  while it records stops and sends.

## 3. Recording

- **WASAPI through NAudio** (already the softphone's and the CRM's library), shared mode, from the chosen device in its own format,
  converted while recording to 16 kHz, 16-bit, mono. The converter is one the program can read (`MediaFoundationResampler` or
  `WdlResamplingSampleProvider`), chosen by measuring. A device that itself gives less than 16 kHz is said in Setup's test.
- **The file:** written as it is recorded to the user's local application data (so a network pause does not lose speech), as WAV with format
  tag 1 (PCM), 16 kHz, 16-bit, mono, and the exact RIFF and data lengths. On Stop: closed; hashed; copied to the dictation folder under its
  final name, 32 lower-case hexadecimal characters from a cryptographic random number and `.wav`, with `CreateNew`; the copy's length
  checked; then `createSpeechJob`. The local file is deleted once the job exists.
- **When a step fails** the local file is kept, the window says what failed, and **Retry** does the rest. A recording never sent is offered
  again at the next start by the same user on that computer. It is deleted when sent or thrown away, and after the days kept.
- **Never deleted on a doubt.** When the recorder cannot say what it saved (a slow disk, a virus scanner that holds the file), the file itself is
  asked: whole, it is sent; shorter than what was said, staff are asked; not readable yet, Retry. Only a file seen to be empty, or gone, is a
  recording lost.
- **Each sign-in's work stays its own.** A recording, an accept or a throw-away still on its way at log-off uses that sign-in's API session, which
  refuses once the sign-in ended; it is done at that user's next sign-in on the computer, never as the next user.
- **The local folder** is the user's own (no other user's account may read it). Its files are patient data: named by random ID, never logged
  by content.
- **Limits:** the warning at 25 minutes, stop and send at 30. A device that disappears stops the recording and keeps what was said: "The
  microphone was disconnected. Send what was recorded?". A disk that fills up does the same, with Dictate Again beside Send.
- **Level and silence:** the level is drawn ten times a second. No sound above the floor for 5 seconds: "No sound from the microphone. Check
  Setup > Chart > Dictation."
- **The prompt** (`SpeechPrompt`): about 400 characters, written like a chart note, from the practice's own terms: the abbreviations of the
  procedure codes it uses most, the surfaces, the speaking provider's name, the tooth numbering, the most important terms last. Never
  anything of the patient's. Built once per sign-in.

## 4. Where dictation goes

`DictationTarget` describes a place: its window and field names for `SpeechPlace`, the record's keys, the words staff read ("Procedure note,
#3 D2392, 12/21/2026"), and how to insert.

| Place | `Window` / `Field` | `Keys` | Opened from My dictations as |
|---|---|---|---|
| Edit Procedure, Notes, where that note can be typed in (it is read-only since FB-3a; Dictate then goes into the visit's group note, below) | `FormProcEdit` / `Note` | `ProcNum` | The patient's Chart, with **Copy Text**, while that note is read-only |
| Group Note, and a group note's row in Progress Notes | `FormProcGroup` / `Note` | `ProcNum` | Group Note, signed or not; Append Note when it is locked |
| Append Note | `FormProcNoteAppend` / `Note` | `ProcNum` | Append Note while it is locked, else Group Note |

- **Dictate** is not shown where the note is read only, but in Edit Procedure (below). A place without a `ProcNum` has empty `Keys`: My
  dictations then offers **Copy Text** and opens the patient's Chart instead of the record.
- A record deleted since: the same. So is a note another user signed since that this user may not edit (Group Note Edit Signed).
- **A signed note that is not locked opens in the Group Note window,** never as Append Note: that window asks before a signature is cleared,
  merges a newer note and alerts the signer.
- **A note being typed in its row** is saved, with its questions, before its window opens, as every other way to that window does. When the user
  goes back to the row, or a draft of that note is kept there, the window does not open and the dictation stays where it is.
- **The job is accepted for the note as it was written,** not for what the box shows.

**The visit's note**, for the microphone's **Note** button: the note box of the window in front when it takes dictation; Edit Procedure in front
does what its Dictate does (below; one beside the program counts while it has the keyboard); else today's group
note of the selected patient, when there is exactly one that takes text; else it does not start, and says "Open today's group note first:
there is none yet that can be typed in, or more than one." (A completed procedure's own note is read-only, so it is not a fallback.)

**Dictate in Edit Procedure** (owner, 2026-12-21) opens the visit's group note over the window and starts recording into it. It shows whenever
dictation is there for the user, though the note box is read only.

- **Which note:** the group note the procedure belongs to; else the patient's group note of the procedure's date. A signed one opens in the Group
  Note window, a locked one in Append Note. With two that take text it says so; it never guesses. One that takes none says why.
- **With none for the visit one is made,** the Chart's way (`GroupNoteL`, the Group Note menu item's code): the visit's completed procedures of the same
  date and clinic are attached, and this one. The window deletes it again when it is cancelled, so no empty note is left. It is not made
  where the Chart would not attach the procedure, or without the note permission it needs.
- **Edit Procedure stays as it is,** with its unsaved changes, neither saved nor closed; the user comes back to it. Its saved date and status count.
- **A procedure not saved yet:** "Save this procedure first. Then dictate into its visit's group note."
- **Press, not hold:** opening another window breaks a hold, so from here the button and the shortcut key start with a press and stop with the next, in
  the note. A key still down as the note opens is no press there.

## 5. My dictations

- **Dictations (n)** on the main toolbar, after Inbox: the user's jobs Ready or Failed, and the recordings never sent on this computer, without the
  one in the Dictation window. Shown when dictation is on for the practice (U8:
  from what was read at sign-in, kept when the API does not answer). Read at sign-in, on the `speech.job.*` events, and each minute while
  the event stream is down.
- **The window** (WPF, a grid): Patient, Where, Recorded, Length, State; the newest first; a list **Show**: Mine, or a provider the user may
  review for. **Open**, **Copy Text**, **Retry**, **Throw Away**. Double-click opens.
- **Open** goes to the patient's Chart and opens the record with its Dictation window at Ready.
- A recording never sent is a row too ("Not sent yet. It is on this computer only."); Open and Retry open its Dictation window.
- From 2 days before its end a row says "Deleted on 12/28 if not reviewed".
- Throw Away asks first, since it cannot be undone.

## 6. What staff read

The failures as in [scribing.md](scribing.md), 8.2. While waiting, and before recording, from `getSpeechTranscriber`:

| State | Said |
|---|---|
| Ready | (nothing) |
| Loading | The transcription computer is getting ready. (At its start, and for a few seconds after another program used its GPU.) |
| PausedForOtherProgram | The transcription computer is busy with another program. Your recording will be transcribed when it is free. |
| Offline | The transcription computer is off. Your recording is kept and will be transcribed when it is back. |
| Ready or any other, with Problem `FolderUnreachable` | The transcription computer cannot reach the dictation folder. Tell whoever looks after the network. Recordings wait or fail until it can. |
| Not served by this API | (nothing until a job has waited 15 seconds: "Waiting for the transcription computer.") |

Dictating a note is never refused for these: the recording waits. A state never ends or fails a job on the screen.

## 7. The worn microphone and its buttons

- **Who:** `listSpeechDevices` gives each device's provider and its buttons' actions, for every computer. Setup > Chart > Dictation writes it.
- **Recognising a device** (`DictationDeviceKey`): the Bluetooth address when Windows gives it, a USB serial number, else its vendor and
  product numbers and name. A key without address or serial number is marked so in Setup: two devices of one model cannot then be told
  apart, and Setup refuses to assign the second. A microphone with its own receiver is known by the receiver, so a provider may have
  several microphones assigned.
- **Recognising the buttons:** Windows' Raw Input (`WM_INPUT`, keyboard and consumer-control pages), which says which device a key came
  from, also when another program is in front (`RIDEV_INPUTSINK`). Only a device assigned in Setup is listened to. A button counts on key
  down, repeats are ignored, and the same button within 300 ms counts once.
- **Raw Input does not take the key away** from the window in front. Setup says so when a learned key is one that types or acts (a letter,
  Enter, Space, a volume key), and suggests F13 to F24.
- **The microphone used:** the connected device assigned to a provider; with several, the one whose buttons were pressed; with none, the
  computer's own choice (section 8), and then the provider is the appointment's, else the patient's primary provider, changeable in the
  Dictation window.
- **Rules** (`DictationButtons`, no window, a table of tests): start, end, and switch; Pause, Undo, Back and Next Tooth only for the mode
  under way; microphone and buttons of different providers: refused; no patient: refused; a window in the way: refused with its title.
- **Two short tones**, started and ended, a third for "not started", and since SCRIBE-5b a fourth for a Perio Chart started in an exam the button
  added ([scribe-structured-entry.md](scribe-structured-entry.md), section 3), through the program's sound output; a setting per computer turns
  them off.
- **Built:** the actions Note and, since SCRIBE-5b ([port note](../port-notes/SCRIBE-5b.md)), Perio with Undo, Back, Next Tooth and Pause, and, since
  SCRIBE-2b ([port note](../port-notes/SCRIBE-2b.md)), Observations with Undo, Back and Pause, and, since SCRIBE-4b
  ([port note](../port-notes/SCRIBE-4b.md)), Treatment with Pause.

## 8. Setup > Chart > Dictation

Built: [port note SCRIBE-1d](../port-notes/SCRIBE-1d.md). One window with tabs **This Computer** (microphone, Test, shortcut key, tones, after how
many minutes voice charting pauses itself, press or hold), **Providers' Devices** (the devices with provider and buttons; **Add Buttons**: "Press the button"; **Add Microphone**: one of those
connected), **Practice** (the settings catalog's Speech part, drawn as the other parts are, with dictation on or off and its folder first,
and who may review for whom) and **Transcription Computer** (the state, what it runs on, with a warning when that is the CPU ("Working
without the graphics card: much slower"), its model and version, jobs waiting, the oldest).

- The microphone, shortcut, tones and voice perio's pause are kept on the computer (`dictation.xml` in the Windows user's local application data); press-or-hold is
  the user's own on every computer, a row for each user in the program's settings table.
- Opening it needs no permission. Practice and Providers' Devices need Security Admin, as the API asks: without it they are read only.
- **Test** records 5 seconds, shows the level and the device's own sample rate, and plays them back; nothing is sent.
- **The dictation folder** is tested when saved, from this computer: a file can be made and deleted there. When it cannot, staff may save it
  all the same.

**Permission:** `SpeechDictate` (10204, the number the API's specification has), "Dictate", in Security's list with no date limit and no
upgrade grant.

## 9. Parts

| Part | Where |
|---|---|
| `SpeechClient` (jobs, transcriber, devices, settings), `SpeechEntry` (whether dictation is there, and why not), `DictationJobFlow` (the states of section 2), `DictationTexts`, `SpeechPrompt`, `PcmWavFile`, `DictationOutbox` (recordings not sent, accepts not made), `DictationButtons`, `MyDictationsLogic` | `OpenPmsDentalBusiness/Api/Speech/`, no window, tested without one |
| `MicrophoneRecorder` behind `IDictationRecorder`, `RawInputButtons` behind `IDictationButtonSource` | `OpenPmsDental/Dictation/` |
| The Dictate button (`DictationNoteBox`) and `DictationHost` (one per main window, as `CrmHost`) | `OpenPmsDental/Dictation/` |
| The Dictation window, My dictations, Setup > Chart > Dictation (WPF) | `WpfControlsOD/Frms/Speech/`, with the program's other WPF windows |

- **The specification pin** moves to `4078a5a` with the operations: `listSpeechJobs`, `createSpeechJob`, `getSpeechJob`, `retrySpeechJob`,
  `acceptSpeechJob`, `discardSpeechJob`, `getSpeechQueue`, `getSpeechTranscriber`, `listSpeechDevices`, `setSpeechDevices`.
- **An older API:** dictation needs the six job operations and the two settings. The transcriber, the devices and `SpeakingProvider` are
  used when the capabilities list them; without them the window says less, devices are not offered, and the job is the signed-in user's.
- **Never on the UI thread:** every call to the API, the share and the disk. **Never in a log or a file name:** the transcript, the patient,
  the prompt.
- **SCRIBE-0's layer** (Whisper.net) was removed as the last step (2026-12-21), when `scribe-speech-to-text` had ScribeBench's corpus writer
  ([port note](../port-notes/SCRIBE-0.md)).

**Not in this package,** built since: play from a passage ([port note SCRIBE-API](../port-notes/SCRIBE-API.md)), which needed the passages' times in what the program
reads of a job (`SpeechJob.Segments`).

## 10. Tests

- **Without a window** (`OpenPmsApiTests`, a new `DictationTests`): each state of section 2 and every way out of it, with a fake recorder
  and the tests' fake API; the note saved, not saved, and the text taken out; accept failing and tried again; the outbox after a crash at
  each step of section 3; the WAV's bytes; the names; the prompt (length, order, nothing of the patient); the texts of section 6; the button
  rules of section 7; a hostile file, a wrong hash, a path that is not a UNC path.
- **Windows** (`UiRefreshTests`, `WindowChecksTests`): each state at 100% and 150%; the three note windows with Dictate; nothing cut.
- **Privacy:** a run with a recognisable transcript and patient leaves neither in the log; `NoHqTests`.
- **By hand**, with a real microphone, and the devices of scribing.md 8.3.
- A gallery, a how-to guide (`dictate-a-note.md`) and the admin's part of it (the folder, the transcription computer).
