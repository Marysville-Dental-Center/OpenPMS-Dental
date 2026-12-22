# SCRIBE-1: dictation into notes, and the worn microphone

Design: [scribe-1-dictation.md](../specs/scribe-1-dictation.md) (the detailed design of [scribing.md](../specs/scribing.md), sections 8.1 to 8.3
and 8.8). Specification: OpenPMS-Dental-API 4078a5a. Built in parts: the part without a window below, the microphone and buttons in
[SCRIBE-1b](SCRIBE-1b.md).

## SCRIBE-1a: the part that needs no window

| Part | Where |
|---|---|
| The pin to 4078a5a and the ten speech operations in the generated client. Everything else the pin passes is additive or a description (43338dd: a claim's PDF and TIFF pages printed with it, whose feature the program already reads); no generated type or operation the program had changed | `tools/api-client/`, `ApiModels.g.cs` |
| The permission **Dictate** (`SpeechDictate`, 10204), in Security's Chart Module after Completed Procedure; no date limit, no upgrade grant | `GroupPermission.cs`, `UserControlSecurityTree.cs`, [openpms-api-permissions.md](../specs/openpms-api-permissions.md) |
| Jobs, the transcription computer, the devices | `SpeechClient` |
| Whether dictation is there for the user, and why not; the two settings | `SpeechSetup`, `SpeechEntry` |
| One dictation from Dictate to the text: the states, texts and buttons of section 2, the limits of section 3 | `DictationJobFlow` (`DictationFlowOptions`, `IDictationEvents`, `DictationEvents`) |
| Recordings not sent, accepts not made; section 3's steps with a recovery at each | `DictationOutbox`, `DictationSender` |
| The dictation folder: UNC path, names, the copy, Setup's test, the check before playback | `DictationFolder` |
| Places, the text at the cursor, what a saved note accepts, the visit's note | `DictationTarget`, `DictationInsertion`, `DictationNoteInserts`, `DictationVisitNote` |
| What staff read | `DictationTexts` |
| The prompt and its terms | `SpeechPrompt`, `ProcedureCodes.GetAbbrsMostUsed` |
| The rules of the worn microphone and its buttons, and of Setup's list of devices | `DictationButtons`, `DictationDevices` |
| My dictations: count, rows, Show list | `MyDictationsLogic` |

All of it but the first two rows is in `OpenPmsDentalBusiness/Api/Speech/`. Nothing in the program opens it yet, so nothing is user-visible but
the permission in Security.

### Choices where the design leaves room

- **Two more states than section 2's table.** *Interrupted*: the microphone was disconnected and the window asks (Send, Throw Away). *Opening*:
  "Starting the microphone" (a second or more for a Bluetooth one), or a job is being read; closing then records nothing.
- **The recorder is started, stopped and disposed in the background** ([port note SCRIBE-1b](SCRIBE-1b.md)); the window says "Saving the
  recording" from the press of Stop and Send.
- **Stopped at 29:58, not 30:00.** The API refuses a recording of more than 30 minutes, and the window's clock looks ten times a second.
- **Dictate Again** starts the microphone first and throws the old result away only once it runs. When the microphone does not start, the old
  text is still there; when the API does not answer the discard, the old result stays in My dictations.
- **Playback reads the whole recording into memory** (at most 58 MB, usually 2), because the hash needs all of it anyway. The file is opened
  so that it can be deleted meanwhile and is closed before a sound is played, so it is never held when the job is accepted or thrown away.
- **"The text was taken out of the note again":** a job is accepted when at least half its words are still in the saved note beside those the
  note had before. Corrected text is accepted; undone or deleted text is not. In doubt the job stays, since accepting deletes it.
- **A recording not sent belongs to a user and an API.** A computer that is pointed at another practice database never sends it there.
- **What a crash leaves while recording** has no lengths in its header; the outbox makes it whole with `PcmWavFile.Repair` before it is offered
  or sent, so what was said is not lost.
- **One job, whatever happens.** Each step is noted before the next. After a copy is whole a job may exist, so the copy is deleted only when
  the API says no job has it; a name already taken finds the job an earlier attempt made.
- **Waiting keeps no session alive.** Every read the flow makes on its own is marked as background, so the API still ends an idle session.
- **Who speaks with a desk microphone and worn buttons:** the provider who wears the buttons. Section 7 gives a microphone nobody is assigned
  to the appointment's provider, but a press already says who is there. It can be changed in the window. Dictate on the screen follows section 7.
- **Two providers' microphones connected, and Dictate pressed on the screen:** the signed-in provider's, else the computer's own choice.
- **A mode that cannot start leaves the one under way running** (Treatment pressed while a note is dictated, in this version).
- **Two group notes today:** the Note button does not guess; it says "Open the procedure or group note first", as with two procedures.
- **Mine, in My dictations,** also has what an assistant recorded for the provider signed in.
- **A folder saved that is not a shared one** shows Dictate greyed with the reason, instead of hiding it as "turned off" does.
- **`FolderUnreachable` is said beside the state's own words** (off, busy), and word for word as section 6 has it, with its remark on live
  phrases, which no screen has until SCRIBE-5.
- **The prompt's terms** are the abbreviations of the codes completed most often in the last 180 days; those that do not fit in 400 characters
  are dropped, the least used first.

### Values to tune with real microphones

The level taken as no sound (`DictationJobFlow.LevelFloor`, 0.002 of full scale) is a guess: high enough for a muted microphone, low enough that
a quiet room is not called silent.

### Tests

`OpenPmsApiTests`: `DictationTests` (every state and way out, waiting, playback, privacy), `DictationOutboxTests` (a crash at each step, accepts, the
folder and hostile files), `DictationRulesTests` (setup, prompt, places, texts, buttons, devices, My dictations), over `FakeSpeechApi`. `UnitTests`:
the prompt's query. `RegistryTests`: the permission.

### Not in this part

The windows and the Dictate buttons, the how-to guide, and the removal of SCRIBE-0's layer.
