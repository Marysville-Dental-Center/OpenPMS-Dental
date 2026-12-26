# Scribing: dictation, structured drafts and ambient notes

Owner decision of 2026-11-26 ([roadmap.md](../roadmap.md), "Scribing with a local speech-to-text model"): "add some scribing features with
OSS voice-to-text local model". Redesigned on 2026-11-30 around one transcription computer and the uses of section 1 (the owner's words in
section 14).

> **Status (2026-11-30): redesigned; the owner answered its questions the same day** (section 15). SCRIBE-0's benchmark
> ([report](../reports/2026-11-29-scribe-benchmark.md)) recommended large-v3 q5_0 as the model (section 5); its packages and the program's
> speech layer, which no screen used, were removed on 2026-12-21 ([port note](../port-notes/SCRIBE-0.md)). Packages in section 13.
> **Refined on 2026-12-19** (owner: "refine the scribe design and see if there are new Anthropic APIs we can leverage for voice"; section 14,
> decisions 11 to 14): drafts carry their quotes and are checked against the transcript, chairside kinds ask for fast output, the drafting
> instructions and lists are cached, and the model is Claude Opus 5.5 for every kind. The OpenPMS API's speech part is built.
> **Refined on 2026-12-21** (section 14, decisions 19 to 30): the program's screens (section 8), the worn microphone whose buttons start
> perio, observations or treatment (8.3), observations live on the tooth chart (8.5), and the order of the packages (section 13). The
> transcription service is a Rust program in a repository of its own, `scribe-speech-to-text` (sections 2 and 4). On the program's side
> SCRIBE-1 (dictation into notes), SCRIBE-5 (perio by voice), SCRIBE-2 (observations), SCRIBE-3 (summaries and filled templates), SCRIBE-4 (treatment), SCRIBE-6 (next steps, lab cases, medical history), SCRIBE-7 (documents) and SCRIBE-8 (recorded visits) are built ([SCRIBE-1](../port-notes/SCRIBE-1.md), [SCRIBE-5](../port-notes/SCRIBE-5.md) and
> [SCRIBE-5b](../port-notes/SCRIBE-5b.md), [SCRIBE-2](../port-notes/SCRIBE-2.md) and [SCRIBE-2b](../port-notes/SCRIBE-2b.md), [SCRIBE-3](../port-notes/SCRIBE-3.md),
> [SCRIBE-4](../port-notes/SCRIBE-4.md) and [SCRIBE-4b](../port-notes/SCRIBE-4b.md), [SCRIBE-6](../port-notes/SCRIBE-6.md), [SCRIBE-7](../port-notes/SCRIBE-7.md),
> [SCRIBE-8](../port-notes/SCRIBE-8.md)); the API's later Features (play from a passage, a
> template's answers by place, Write Again) are used ([SCRIBE-API](../port-notes/SCRIBE-API.md)); not yet tried with real voices.

## 1. What it does

Staff speak; the program turns the speech into a **draft**; the person who spoke checks it and accepts it; Open PMS saves it through the
same code that saves it when typed, with the usual note history and security log. Nothing is filed without that acceptance.

| Use | Spoken as | Becomes | Package |
|---|---|---|---|
| Visit and clinical notes | Dictation | A note, or a summary of the dictation, in the note field it was started from | SCRIBE-1, SCRIBE-3 |
| The practice's note templates (auto notes with prompts) | Dictation | The template's blanks filled (anesthetic, carpules, shade, materials) | SCRIBE-3 |
| Perio charting | Live dictation, phrase by phrase | Probing depths, bleeding, suppuration, recession, mobility, furcation, filled as they are spoken | SCRIBE-5 |
| Observations (an exam called out) | Live, phrase by phrase; or one recording | Missing teeth, existing work and findings on the tooth chart (sections 7.1 and 8.5) | SCRIBE-2 |
| Endodontic measurements | Dictation | Working lengths per canal and reference points | SCRIBE-2 |
| Treatment plans | Dictation | Planned procedures: tooth, surfaces, CDT code, priority, the finding in the provider's words; a finding with no treatment a condition on the chart (section 7.1) | SCRIBE-4 |
| Completing procedures | Dictation | The planned procedure set complete, its note filled; with no planned procedure, existing work on the chart (section 7.1) | SCRIBE-4 |
| Next steps | Dictation | An appointment request, a task for the front desk, a referral | SCRIBE-6 |
| Lab slips | Dictation | A lab case: restoration, material, shade, due date | SCRIBE-6 |
| Prescriptions | Not dictated (owner, 2026-12-21: "No voice prescriptions") | | |
| Medical history said aloud | Dictation | A flag on the medical history and medication list, never an automatic change | SCRIBE-6 |
| Claim narratives, referral letters, the after-visit summary for the patient | Written from the chart's accepted notes and procedures, however they were entered (typed, dictated or from an ambient recording) | A draft document; the patient's summary in plain language (what was done, what is next, aftercare) | SCRIBE-7 |
| Consultations and new-patient exams | **Ambient recording**, opt-in (section 9) | A narrative note written from the conversation | SCRIBE-8 |
| A few operatory commands | Fixed voice commands | "Next tooth", "back", "repeat", "undo" | SCRIBE-5 |

**Hybrid** (owner, 2026-11-30: "I think hybrid makes sense"): **dictation** for everything structured, where the speaker talks to the
program in note language; **ambient recording** only for consultations, opt-in per office, per visit and per patient (section 9).

**Never automatic:** allergies, medications and prescriptions are always drafts with the uncertain parts marked; voice commands are a
small fixed set, and a command that is not recognised exactly does nothing.

## 2. How it works: the transcription host

A practice needs one computer with a capable GPU (owner, 2026-11-30, section 14). Workstations record; that computer, the
**transcription host**, turns recordings into text, and **that is all it does** (owner, 2026-11-30: "Keep the program in this computer
simple, all it does is process the speech to text queue"; one function per component, common rules). The drafts are made elsewhere:

1. **A workstation records** the dictation and writes it as a WAV file (16 kHz, 16-bit, mono; about 1.9 MB a minute) directly to the
   practice's file share, in the dictation folder (section 10), named by a random ID only. The service takes plain PCM only (format tag 1,
   never `WAVE_FORMAT_EXTENSIBLE`, which Windows' capture often gives) whose RIFF length is the file's: the workstation converts, closes
   the file, hashes it, and creates the job only once the file is whole on the share.
2. **It creates a job in the OpenPMS API** (section 11): the job's kind (note, perio, treatment plan, ...), the patient, the place it
   came from (the window and the record it fills), the author, the file's name and its SHA-256. The API is the job's one home; the share
   holds only the audio.
3. **The Open PMS Transcription service** on the transcription host hears of the job through the API's event stream (or a poll every few
   seconds when the stream is down), claims it, reads the file from the share, checks it (section 10), transcribes it with Whisper on the
   GPU with the prompt the job carries (sections 4 to 6), and **posts the transcript**; the job becomes *transcribed*. It knows nothing
   of notes, charts, treatment plans or Claude.
4. **The draft is made where it belongs:**
   - **Fixed-shape speech** (perio, existing conditions, measurements): Open PMS on the workstation runs the rule-based reader of section 6
     on the transcript, at once and locally.
   - **Free-form uses** (summaries, templates, treatment plans and the rest): Open PMS asks the OpenPMS API for a draft of the job's kind;
     the API sends the transcript to Anthropic's API with the schema of that kind and returns the draft (section 7). The API holds the
     Anthropic key and makes every such call, so the key and the agreement with Anthropic concern one component only; only when the
     office has turned drafts on.
   - **Plain transcripts** (a note dictated word for word) need no draft.
5. **The job becomes *ready*:** the workstation shows it in **My dictations** and, when the window it came from is still open, in that
   window's review panel (section 8), after checking every structured item with Open PMS's own rules (section 7).
6. **The author accepts, edits or discards.** Open PMS saves the accepted draft through its usual code and closes the job; the service,
   tidying its own queue, deletes the audio of every closed or expired job (section 10).

**Live phrases** (perio, SCRIBE-5; observations, SCRIBE-2) use a short path instead of the share: the workstation cuts the audio at each
pause and sends the phrase (at most 128 KiB, about 4 seconds) to the API's live speech operation, the API hands it to the host over its
event stream, the host's text comes back the same way, and the workstation's reader fills the chart, about 1 to 2 seconds after the
speaker stops (section 3). Nothing is written to the share, and nothing leaves the practice.

**Why this shape:** one GPU serves every workstation; no workstation needs a GPU, the model or its runtimes, so the setup package does not
grow by the model's 1 GB (this supersedes the owner's answer of 2026-11-29 that the model be part of the setup, section 14); the CPU and
onboard-graphics questions of the per-workstation design no longer arise; and the API, the practice's one home for its data, knows every
job and its state.

**The service** is a program of its own repository, `scribe-speech-to-text` (owner, 2026-12-21): a Rust Windows service over whisper.cpp.
Its whole job: claim the next job or live phrase, read and check the audio, transcribe it, post the text, and delete the audio of closed
jobs. It holds no Anthropic key, no reader, and no knowledge of what the text becomes. It is an OpenPMS API client registered as a
**Service** client with its own certificate (the API's client registry; Architecture `docs/auth-model.md`); it never connects to the
database. It has its own setup, with the model and its SHA-256 check (section 5). This supersedes the .NET service of this repository the
design had until then.

**Another program may come first on the host's GPU** (a setting of the service that names the programs). While one runs, the service
claims nothing, a job under way stays Transcribing, possibly for many minutes, and phrases wait. A service that stops in the middle of a
job gives it back when its lease lapses (15 minutes by default). The screens say this (8.1) and never time a job out.

## 3. How long it takes

From the end of speaking until the draft is on screen, on the benchmark's GPU (NVIDIA RTX A1000), with the model kept loaded:

| Step | Time |
|---|---|
| The workstation writes the file to the share and creates the job | under 1 s |
| The host hears of the job | at once through the event stream (up to the poll interval without it) |
| Whisper transcribes | about 1.1 s for each 30 seconds of speech (measured per 30-second pass; whisper.cpp pads every pass to 30 s): 2 to 3 s for a one-minute dictation, 10 to 12 s for five minutes |
| A rule-based reader (perio, conditions, measurements) | milliseconds |
| Claude writes the summary or structured draft | several seconds to about 20 s, by model and length (measured in SCRIBE-3) |
| The workstation hears the job is ready | at once through the event stream |
| **A one-minute dictation, total** | **about 3 to 5 s for a transcript or a reader's draft; about 10 to 30 s with Claude** |
| **A live phrase** | **about 1 to 2 s** (the service's benchmark, synthetic speech, with a recording under way: 1.3 s median, 2.8 s at the 90th percentile, 4.5 s at the slowest) |

- **One GPU, one queue:** jobs run one at a time, live phrases first. A handful arriving together finish within about half a minute.
- **The host's other work** (when it also runs other heavy programs) slows transcription; the service runs at normal priority and
  records each job's wait and run time, so the practice can see it.
- **When the host is off,** jobs wait in the API and run when it is back; the workstation says "waiting for the transcription computer".
  Live phrases say so at once and perio offers the existing voice perio charting (Windows speech recognition, section 6).

## 4. The engine

- **whisper.cpp** (MIT licence), the C/C++ implementation of OpenAI's Whisper models (whose code and weights are MIT-licensed too). Native
  64-bit, on the GPU through Vulkan (any vendor), with the CPU as the fallback.
- **In the service, through whisper-rs** (owner, 2026-12-21: "Rust + whisper-rs"; crates.io), the Rust binding of whisper.cpp. Its design
  document has the decoding, the windows a recording is cut into and the measurements.
- **The program loads no engine.** SCRIBE-0's C# layer (`OpenPmsDentalBusiness/Speech/`, over Whisper.net from NuGet), which nothing but
  `tools\ScribeBench` and its tests used, was removed with its packages on 2026-12-21, and ScribeBench moved to `scribe-speech-to-text` (owner,
  2026-12-21: "Remove and move the tool to the new scribe-speech-to-text repo"). Section 13.1 keeps the record of what it was. The rule-based
  readers of section 6 (`OpenPmsDentalBusiness/Speech/Readers/`) are the program's own and stay.
- **CUDA is not used:** its runtime needs NVIDIA's CUDA runtime and cuBLAS, which have no published source.

## 5. The model

Measured by SCRIBE-0 ([report](../reports/2026-11-29-scribe-benchmark.md); synthetic dental dictation with the benchmark's prompt, on an
NVIDIA RTX A1000 through Vulkan):

| Model | File | GPU memory | Words wrong / dental terms wrong | Time after a short clip |
|---|---|---|---|---|
| **large-v3 q5_0 (the default)** | 1.03 GB | 1.8 GB | 6.4% / 8.0% | 1.1 s |
| large-v3 | 2.95 GB | 3.8 GB | 6.5% / 8.0% | 1.1 s |
| large-v3-turbo q8_0 (the next candidate) | 0.83 GB | 1.3 GB | 8.7% / 10.8% | 0.8 s |
| medium | 1.46 GB | 2.1 GB | 8.2% / 11.9% | 0.8 s |
| small q5_1 | 0.18 GB | 0.55 GB | 13.9% / 16.7% | 0.3 s |

- **The default is large-v3 q5_0** (`ggml-large-v3-q5_0.bin`, SHA-256
  `d75795ecff3f83b5faa89d1900604ad8c780abd5739fae406de19f23ecd98ad1`): the most accurate model measured, 1.8 GB of GPU memory.
- **Installed with the service only,** by its setup, which checks the file against that SHA-256; any other file is refused, with the reason
  in the log (CLAUDE.md, untrusted input). Nothing is downloaded at run time, and the program's own setup package does not carry it.
- **The GPU is chosen by name** in the service's settings (the Vulkan device order is the driver's); without a usable GPU the service runs
  on the CPU and says so in its status, since a one-minute dictation then takes several minutes.
- The model's licence (MIT) is listed in THIRD-PARTY-NOTICES.txt and shown in the service's About.

## 6. Dental vocabulary and the rule-based readers

- **A prompt** given to Whisper with each job: the office's own terms, built from what the program already has (the procedure code
  abbreviations the office uses, provider names, the tooth numbering system in use, surface letters), under the 224 tokens whisper.cpp
  keeps. No CDT descriptor text in the program (the project's copyright rule); the office's own procedure codes come from its database.
  **About 400 characters, written like a chart note, the most important terms last:** past the first 30 seconds the service adds up to 400
  characters of the text so far after it, within the same 224 tokens. On the service's synthetic charting dictations a prompt written as a
  note had half the dental terms wrong that a list of terms had (2.8% against 5.6%); real voices will show less.
- **Normalising** after recognition, in tested code without a window: tooth numbers ("tooth number fourteen" to "#14"), surfaces ("mesial
  occlusal distal" to "MOD"), quadrants and sextants, numbers as digits, millimetres, the office's tooth numbering (Universal, FDI, Haderup,
  Palmer).
- **The rule-based readers** (`OpenPmsDentalBusiness/Speech/Readers/`), for speech with a fixed shape, run in Open PMS on the workstation, on
  the transcript the service posted, with no outside service: **perio** (tooth, then six depths in charting order, bleeding, suppuration, recession, mobility, furcation, and the commands),
  **existing conditions** (missing teeth, existing restorations by tooth and surface, root canals, implants, fractures), and
  **measurements** (canal, working length, reference point). Because they know what comes next (six depths per tooth, teeth in charting
  order), they correct what the benchmark found Whisper gets wrong in dental speech: "tooth" heard as "two", "4 4 5" written "445", "MO"
  written "ammo", "buccal" written "buckle". What a reader cannot read is marked, never guessed.
- **The existing voice perio charting** (`OpenPmsDental/UI/Voice/VoiceController.cs`, `FormPerioVoice`; Windows speech recognition with
  a fixed grammar) stays beside SCRIBE-5's, which has every command of it but the spoken feedback (owner, 2026-11-29: "Move to Whisper
  later"): for a practice without dictation, and for when the transcription computer cannot be used.
- **Measured** against SCRIBE-0's baseline: the word and dental-term error rates with the prompt, the normalising and each reader.

## 7. From speech to structured data

For the free-form uses, Open PMS asks the **OpenPMS API** for a draft, and the API sends **the transcript only** to Anthropic's API, with the practice's own lists the draft must choose
from, and asks for **structured output** (the API's `output_config.format` with a JSON schema): the reply can only be a draft of that
shape.

- **Treatment plans:** each item a tooth (in the office's numbering), surfaces from the five letters, a procedure code chosen from the
  practice's own procedure code list (sent with the request, so no code can be invented), a priority and a note; anything uncertain ("probably
  PFM") comes back marked as a question, not a choice.
- **Open PMS checks every item with its own rules** before it is shown: a valid tooth for the code, the surfaces the code's treatment area
  needs, not a tooth already extracted, the code active in the practice's list. Where a code follows from the facts (a composite's code from
  the number of surfaces and the tooth's position), the program computes it and the model's choice is only compared with it.
- **Summaries, templates, next steps, lab slips, prescriptions, documents:** each its own schema; a template's blanks are its prompts;
  a prescription draft names the drug, strength, directions and quantity from the practice's list, with any unclear field marked.
- **What is sent:** the transcript and the lists, never the patient's name, birth date or chart number; the API returns the draft on the job,
  which already names the patient. Clinical speech can still identify a patient, so it is treated as patient information (section 10).
- **The model:** Claude Opus 5.5 for every kind (owner, 2026-12-19: "Opus 5.5 only"; no cheaper model is measured or offered), with
  adaptive thinking and the effort set per use (lower for summaries, higher for treatment plans), the effort measured in SCRIBE-3 and
  SCRIBE-4; the Anthropic key in the API's own key store (section 10). Anthropic's Messages API still takes no audio (checked 2026-12-19),
  so transcription stays with Whisper on the transcription host.
- **Quote-checked drafts** (owner, 2026-12-19, "Quote-checked drafts"): each item of a draft, and each section of an ambient note,
  carries the words of the transcript it rests on (`Quotes`, verbatim). The API checks them against the transcript and marks the item
  `Verified` true or false; it never drops an item. The review panel shows an unverified item marked (section 8). Each quote carries its
  character offset in the transcript and, from the segments' times the transcription service posts with the text (each a phrase
  or a sentence, not a word), its start in seconds, where **Play** starts.
- **Fast output for chairside kinds** (owner, 2026-12-19, "On for chairside kinds"): treatment plan and completing-procedure drafts, which a
  provider waits for in the chair, ask for Anthropic's fast mode (faster output at a higher price), a speech setting for each kind in
  **Setup > Chart > Dictation**, kept by the API (its catalog of kinds); the other kinds stay at standard speed. A setting, so the practice can turn
  it off.
- **Cached instructions and lists** (owner, 2026-12-19, "Cache instructions + lists"): the API's drafts request puts the instructions and
  the practice's lists first, cached (prompt caching), and the transcript last; the program changes nothing for it.
- **What may carry patient information** (the API's design, from Anthropic's documents of 2026-12-19): only the features the office's
  agreement with Anthropic covers are used for drafts (the Messages API, structured outputs, prompt caching, fast mode); no batch, file
  upload, message threads, managed agents or beta feature carries a transcript.
- **Off until the office turns it on,** and only once the office's agreement with Anthropic covers patient information (section 15).
  Without it, the readers of section 6 and plain transcripts still work.

### 7.1 Diagnoses and treatment, concretely (SCRIBE-2 and SCRIBE-4)

The owner (2026-12-19): "Make the design for scribing more concrete for the part for recording diagnosis and treatment. If there are
standards, use standard". What a provider says at the chair becomes records the program already has, coded by the standards the program
already uses on claims; nothing new is stored. The owner's answers of the same day (section 14, decisions 15 to 18) shape it: findings are
coded by **CDT and the provider's own words**, not by a diagnosis code system, and a procedure needs its CDT code, which is what claims
send.

**The standards**

| What | Standard | Where it is kept |
|---|---|---|
| Teeth | ADA Universal numbering (permanent 1 to 32, primary A to T), stored as today; spoken in the practice's numbering (Universal, ISO 3950 / FDI, Palmer or Haderup, the preference `UseInternationalToothNumbers`) and converted by `Tooth.Parse` | `procedurelog.ToothNum`, `ToothRange`; missing teeth in `toothinitial` |
| Surfaces | The ADA's letters M, O, I, D, B, F, L (V in Canada), tidied by `Tooth.SurfTidyFromDisplayToDb` | `procedurelog.Surf` |
| Areas | The procedure code's treatment area (`TreatmentArea`: surface, tooth, tooth range, quadrant UR UL LL LR, sextant, arch U L, mouth) | `Surf` holds the quadrant, sextant or arch, as the Chart enters them |
| Procedures and findings | **CDT**, the ADA's codes, from the practice's own procedure code list (its licensed copy; only codes not hidden), with the practice's own codes for conditions and existing work where it has them | `procedurelog.CodeNum` and its status |
| What the provider found | The provider's own words, as said | The procedure's note (`procnote`) and the visit's clinical note |
| Priority and prognosis | The practice's Treatment Priority and Prognosis lists (definitions), when they are said | `procedurelog.Priority`, `Prognosis` |

**No diagnosis code from dictation** (the owner: "Use CDT code and human language"). The draft sets no ICD-10-CM, SNOMED CT or SNODENT
code. A procedure's diagnosis codes stay what the program sets for any new procedure today (the procedure code's own diagnostic codes,
else the practice's default), and staff change them in Edit Procedure as before; a payer that asks for one gets what it gets today.

**What the provider says, and what it becomes.** Each item of a draft is one of four kinds:

| Kind | Said, e.g. | Becomes |
|---|---|---|
| **Planned treatment** | "Plan MO composite on three, priority one." "Crown on fourteen, porcelain." "Scaling and root planing, upper right, four or more teeth." | A planned procedure (status TP, `DateTP` today, the provider speaking): the CDT code, tooth or area, surfaces, units, the priority and prognosis said. What was said about it, the finding in the provider's words included ("MO caries into dentin"), is a line for the visit's note: the program writes no note into a planned procedure ([FB-3g](../port-notes/FB-3g.md)). |
| **Completed treatment** | "Completed MO composite on three, two carpules lidocaine with epi, shade A2." | The planned procedure it matches (the same code, tooth and surfaces among the patient's planned procedures) set complete through the Chart's own Set Complete (its fee, estimates, permissions and the attachment prompt of CH-AUTO-3), the provider speaking as its provider, with what was said as a line for the visit's group note, where the program keeps notes ([FB-3](../port-notes/FB-3.md)). Several matches, or one planned as another code of the same kind or with other surfaces: a question. **No match:** the owner, "This is an observation. Record it as a state in the chart": it is recorded as existing work (below) of the one speaking, Existing Current Provider, never as a completed, billed procedure; treatment done without a plan is completed in the Chart as today. |
| **Existing work** (SCRIBE-2, live, the rule-based reader; 8.5) | "Existing crown on fourteen." "Nineteen missing." "Root canal on thirty, done elsewhere." | Existing work as the Chart records it: a procedure of status Existing Other (`EO`, the default: work found at the exam) or Existing Current Provider (`EC`, when "done here" is said) with its CDT code, and missing teeth as the tooth chart marks them (`toothinitial`). |
| **Finding with no treatment planned** (SCRIBE-2, live, for the forms the reader knows; SCRIBE-4 in a treatment statement) | "Watch nineteen, incipient caries on the occlusal." | Both (the owner: "Both"): a **condition** on the tooth chart, a procedure of status Condition (`Cn`) with the practice's code for it (a setting, "Condition code for a finding without treatment", empty by default) and the words said as its note; and a line in the visit's clinical note. With no condition code set, only the line. |

**The provider of every item** is the one speaking: the provider the microphone is assigned to (8.3; owner, 2026-12-21), not the user
signed in.

A finding said with a plan ("three MO caries into dentin, plan MO composite") is the planned item's own words, not a separate record.

**The draft** (the API's structured output; one item):

```
{ "Kind": "PlannedTreatment",
  "ToothNum": "3", "Surfaces": "MO", "Area": "",
  "CodeNum": 1234, "Units": 1,
  "PriorityDefNum": 501, "PrognosisDefNum": 0,
  "Words": "MO caries into dentin",
  "Note": "",
  "Question": "",
  "Quotes": [ { "Text": "three MO caries into dentin", "Offset": 118, "Start": 7.4 } ],
  "Verified": true }
```

The lists the API sends with the request are the practice's own: its procedure codes (number, code, description, treatment area), its
priority and prognosis definitions, the condition code, and the tooth numbering. The model chooses a code from them by number; it never
writes one, and the API refuses a number not in the lists. `Words` is the provider's finding in their words, never rephrased. Anything it
is unsure of comes back in `Question` ("porcelain or zirconia?"), with no choice made; `CodeNum` 0 is a question until a code is chosen.
`ToothNum` is the tooth as said, in the practice's numbering (the example is a practice on Universal numbering); the program converts it
with `Tooth.Parse`. A missing tooth has no field: it comes as existing work with `CodeNum` 0, and the program knows it by its own reader's reading of the quote. `DoneHere` (true only when "done here" was said and quoted) chooses Existing Current Provider over Existing Other.
In the specification (`244d468`): no field is null (empty or 0 is "not said"); each quote is `{Text, Verified, Offset, Length, Start}`,
`Offset` and `Length` in the stored transcript's characters (UTF-16, as C# indexes a string) and `Start` the second its Whisper segment
starts; an item is `Verified` only when it has a quote, every quote is found (words of letters and digits in a row, case, spaces and
punctuation ignored) and its `Words` are found. Free text (a summary, a procedure's note, an ambient note) comes as sentences or
paragraphs, each with its own quotes. A "completed" item is passed through as said; the program matches it to the patient's planned
procedures (above).

**The program's checks**, before anything is shown (each failure marks the item with the reason; nothing is dropped):

- the tooth is valid in the practice's numbering (`Tooth.IsValidEntry`) and, for a primary tooth, the code allows one;
- the area fits the code's treatment area: surfaces for a surface code, a tooth for a tooth code, a quadrant, sextant or arch, a tooth range
  where the code allows it (`AreaAlsoToothRange`);
- the surfaces are valid letters for the tooth (an incisal surface only on an anterior tooth);
- the tooth is not missing or extracted on the chart (unless the code is for a missing tooth: an implant, a bridge pontic);
- the code is in the practice's list and not hidden; where the practice's AutoCodes give the code from the tooth and the surfaces
  (the conditions of `AutoCodeItems`, all of them met: `GetCodeNum` itself gives an AutoCode's first code when none is), the program's code is used and the model's is only compared with it,
  a difference marked;
- a planned item already planned (the same code, tooth and surfaces) is marked as a duplicate;
- every item has its CDT code (the owner: "need CDT because that's what claims send"); one without is a question until a code is chosen.

**The review** (sections 8.5 and 8.6): each item a line with its kind, tooth, CDT code and description, surfaces, the provider's words, priority; the
quotes it rests on; its marks. Correcting uses the program's own pickers (the procedure code list, the definitions). Only ticked items are
saved, through the Chart's usual code and its permissions (`ProcComplCreate` for completing; the Chart asks for none to enter planned treatment, existing work or
conditions), with the usual security log entries.

Built: [port note SCRIBE-4](../port-notes/SCRIBE-4.md) (the logic) and [port note SCRIBE-4b](../port-notes/SCRIBE-4b.md) (the window).

## 8. The screens

All are ordinary windows and panels (CLAUDE.md, "Native UI"), on the layout grid, in the theme's fonts and colours, with galleries at 100%
and 150%. Two families: **notes** (8.1, 8.2), text put into a note, and **structured entry** (8.4 to 8.6), readings and chart items. The
worn microphone's buttons (8.3) start either. In detail: [SCRIBE-1](scribe-1-dictation.md),
[perio, observations, treatment](scribe-structured-entry.md) and [orders, documents, recorded visits](scribe-orders-documents-visits.md).

### 8.1 Dictating a note (SCRIBE-1)

**Dictate** is a button beside Auto Note above the note box (as built, [port note SCRIBE-1c](../port-notes/SCRIBE-1c.md)), in **Edit Procedure** (Notes; while that note is read-only it opens the visit's group note and records into it), **Group Note** and **Append Note**
(owner, 2026-12-21). It shows when dictation is on for the practice and the user may dictate (`SpeechDictate`); while the OpenPMS API
cannot be reached it is greyed and its tooltip says why. It starts with a click, the shortcut key (or a foot pedal set to send it), or a
button of the worn or handheld microphone; on screen each user chooses press to start and stop, or hold to talk.

**The Dictation window** (until 2026-12-21 drawn as a bar and a panel in the note's window, which has no room for them at 150%): one small ordinary
window beside the note's, for recording, waiting and the review (8.2). While recording it is the **bar** the sections below speak of:

| Control | What it does |
|---|---|
| The line | A red dot, the time, the microphone's level, **the patient's name, where the result will go, and who is speaking**, so nothing is dictated into the wrong chart |
| **Pause / Resume** | For an interruption |
| **Stop and Send** | Ends the recording and sends it |
| **Cancel** | Throws the recording away; nothing is sent or saved |

- The recording belongs to its window and record: selecting another patient does not move it. Closing the window asks whether to send it
  or throw it away. One recording at a time on a computer.
- It warns 5 minutes before the 30-minute limit, then stops and sends. A microphone that gives no sound for a few seconds is said in the bar.
- **Waiting:** the bar says "Transcribing"; typing goes on, and nothing typed is overwritten. A job may stay Transcribing for many minutes
  while the transcription host's GPU serves another program (section 2), so **no screen times out on it**. With the host busy or off, the
  bar says which, that the recording is kept, and that the window can be closed.

### 8.2 Reviewing a note, and My dictations (SCRIBE-1)

The Dictation window becomes the review panel when the text arrives (from My dictations: with the record's own window):

| Control | What it does |
|---|---|
| The transcript | Can be corrected first |
| **Add to Note** | Puts the text at the cursor; never replaces what is there |
| **Play** | Plays the recording until the job is closed. A click in the text plays from that passage: the service times phrases or sentences, not words |
| **Dictate Again** | Discards this result and records again |
| **Throw Away** | Discards the job; the audio is deleted |
| **Show** (SCRIBE-3; with drafts on) | As Dictated, Summary, or Filled Template: a draft of the note with what to check marked ([scribe-structured-entry.md](scribe-structured-entry.md), section 5) |

The window's own OK saves the note, with its note history, signature and security log, and only then is the job accepted and its audio
deleted. When the window is cancelled, the job stays ready in My dictations.

**My dictations:** a **Dictations (n)** count on the main toolbar (jobs ready or failed) opens the user's jobs: the patient, where the text
goes ("Procedure note, #3 D2392, 12/21"), when, how long, and the state in words. **Open** opens the record with the review panel, or Append Note
when the note has been locked since. Users who may review for a provider can show that provider's. A row says when its audio will be
deleted unreviewed, from 2 days before.

**Failures, in words:**

| Reason | Staff see | Offered |
|---|---|---|
| `no_speech` | Nothing was heard in the recording. | Dictate Again, Throw Away |
| `missing_file` | The recording could not be reached. (The share may have been away for a moment.) | Retry, Throw Away |
| `wrong_hash`, `bad_format`, `bad_name`, `outside_folder` | The recording could not be read. Dictate it again. | Dictate Again, Throw Away |
| `engine_error`, `lease_lapsed` | The transcription computer could not finish it. | Retry, Throw Away |
| `too_long` | Stopped before it is sent (the limit above) | |

### 8.3 The worn microphone and its buttons

Owner, 2026-12-21: "the doctor wears a mic and mic has buttons. depending on which button the doctor presses, it triggers voice perio chart
or voice charting or voice treatment"; "We'll likely have the mic and bluetooth buttons be 2 separate devices. The devices can have many
buttons"; "Each doctor has their assigned mic and [buttons]".

- **Two devices, one provider.** A microphone and a button device are assigned to a provider in Setup > Chart > Dictation. The provider wearing
  them is **who is speaking**: the bar names them, and the procedures get them, whoever is signed in. The two must be assigned to the
  same provider; otherwise nothing starts, and the bar says so. A microphone assigned to nobody (one at a desk) speaks for the
  appointment's provider, which can be changed on the bar.
- **Connected in each room.** The provider connects both devices to the computer of the room they are in, and that computer's selected
  patient is the one spoken for. The bar shows both devices, connected or not. What connecting takes depends on the devices, and is tried with them first (below).
- **Press on, press off.** A button starts its mode, and the same button ends it. Another mode's button ends the current mode and starts its own.
- **It opens the right place** for the selected patient: the Perio Chart, or the Chart's Dictation tab. A tone and the bar confirm the mode
  and the patient; a different tone says it did not start, and the bar says why: no patient selected, a window open that must be finished
  first, no permission, or the host busy or off.
- **What a button can do** (a list in Setup > Chart > Dictation; "Press the button" learns which is which): **Perio**, **Observations**, **Treatment**, **Note** (dictation into the
  visit's note), **Pause**, **Undo**, **Back** and **Next Tooth**. **Add to Chart** is not in the list: saving needs eyes on the screen.
- **The button device** is one Windows sees as a keyboard or a media remote. The program listens to the assigned device only, not to the same key on
  another keyboard. Its buttons should send keys nothing else uses (F13 to F24), since Windows also passes them to the window in front.

**To prove with real devices before one is recommended** (at SCRIBE-1's start): the sound a wireless microphone really gives (Bluetooth's
call audio can be as low as 8 kHz, which would cost accuracy) and its error rate on the benchmark; how long the buttons take to answer
after they have gone to sleep; what reconnecting in another room takes; how each device is recognised as the same one on every computer;
and whether both can be disinfected.

### 8.4 Perio, live (SCRIBE-5)

In the Perio Chart, **Start Voice Charting** and **Stop**, or the Perio button. The workstation cuts the speech at each pause and sends the phrase (section 2); the
perio reader fills the cells in charting order, the current tooth highlighted. What it cannot read is shown ("Did not catch that") and not
entered. **Back**, **Repeat**, **Undo** and **Next Tooth** are buttons on screen and spoken commands. The grid is the review: each reading is seen as it is entered, and the exam is saved
as the Perio Chart saves today. With the host busy or off it says so at once and offers the Windows speech recognition it has now.

### 8.5 Observations on the tooth chart, live (SCRIBE-2)

A **Dictation** tab in the Chart, beside Enter Treatment and Missing/Primary: one place for what is spoken onto the chart.

- **Voice Charting** (or the Observations button) listens while the doctor calls out the exam. The conditions reader (section 6) turns each phrase into a
  line of the tab's list a second or two later, and the tooth chart draws it **pending**, apart from what is saved, so the assistant sees it on
  its tooth while the doctor is still there. A phrase the reader cannot read is listed as said, to be entered by hand.
- The assistant corrects a line with the program's own pickers, and **Add to Chart** saves the ticked ones (section 7.1, "Existing work" and
  "Finding with no treatment planned").
- **Recorded instead:** the exam can be dictated as one recording and read afterwards into the same list.
- The pending list is kept on that computer until it is added or thrown away; leaving the patient with lines pending asks.

### 8.6 Treatment, recorded (SCRIBE-4)

**Dictate** > **Treatment** on the same tab (or the Treatment button) records the statement whole, because the draft needs all of it. The draft
(section 7.1) fills the same list, each line with its kind, tooth or area, surfaces, CDT code and the practice's description, priority and the provider's words.

- **Ticks:** a line that passes every check starts ticked; a completed one, which is a charge, only when its own words also say plainly that it was done
  ([which ones](../port-notes/SCRIBE-4b.md#which-completed-lines-tick-themselves)). One with a mark or a question starts unticked until someone settles it. Only
  ticked lines are saved, by **Add to Chart**, which says beforehand how many it completes, what that charges and, when it is not today, for which day.
- **Marks:** an item, sentence or paragraph (or an ambient note's section) whose quotes the API did not find in the transcript is marked
  "Not found in the dictation: check"; its quotes are shown, the found ones highlighted in the transcript, and **Play** starts where its
  words were expected. A template's blank left empty (never spoken, so without a quote) is not marked.
- **Questions** ("porcelain or zirconia?") are answered with the procedure code list.

### 8.7 Ambient recording (SCRIBE-8)

**Record Visit**, **Pause** and **Stop** on the appointment and the Chart, a recording indicator visible in every window while it runs, and
the patient's consent (section 9). Every section of its note is confirmed by the reviewer.

### 8.8 Setup > Chart > Dictation

| Part | What | Kept |
|---|---|---|
| This computer | The microphone and its test (record, play back, level), the shortcut key | On the computer |
| Each user | Press to start and stop, or hold to talk (on screen) | With the user's settings |
| Providers' devices | Each provider's microphone and button device, and what each button does | For the practice, so every room knows them |
| The practice | Dictation on or off, the dictation folder's path, days kept (7), who may review for which provider; drafts (Claude) and fast output for each kind (SCRIBE-3); ambient recording (SCRIBE-8) | The API's settings (section 11) |
| The transcription host | Its status: ready, loading, busy with another program, or off; GPU or CPU; the model | Read from the API |

The host's own settings (the GPU by name, the folder as it sees it, its certificate) are in the service's settings file.

## 9. Ambient recording (consultations)

- **Off by default** for the practice; when on, offered only on the appointment types the office lists (consultations, new-patient exams).
- **Consent per patient**, asked before the first recording and again when the text changed, and kept by the OpenPMS API (agreed, declined,
  when, by whom); a declined patient cannot be recorded. The consent text is the office's own (a setting), since recording laws differ: many
  states need everyone's consent.
- **The spoken announcement is recorded:** pressing **Record visit** starts recording at once and shows the office's announcement (a
  setting) for the provider to read, then asks "Did everyone agree?": **Yes** continues, **No** stops and discards. Some states accept
  consent given to a recorded announcement, so the announcement is always the start of the recording. Resuming after a pause shows a
  shorter line ("We're recording again", a setting).
- **Visible and stoppable:** the indicator shows in every window while recording; Pause and Stop are always one click away; the recording
  stops on its own when the appointment is set complete or after a time limit (a setting, 60 minutes by default).
- **Whisper transcribes the whole conversation** (about 1 to 2 minutes of GPU time per hour of audio); Claude, through the API, writes the narrative note
  from it with a schema of its own (complaint, history, findings discussed, plan discussed, the patient's questions). Whisper does not tell
  speakers apart, so the note says what was discussed, not who said each line.
- **Not the patient's summary:** this is the clinical note for the chart. The after-visit summary for the patient (SCRIBE-7) is written
  from the chart's accepted notes, so every visit gets one; when a consultation was recorded, its accepted note is one of them.
- **Reviewed harder:** the draft is marked "written from a conversation", and the provider confirms each section before it is saved.
  Numbers, codes and surfaces are never taken from ambient recording into structured data; those are dictated.

## 10. Storage, privacy and security

- **The dictation folder** on the practice's file share: staff's accounts may create files in it and read and delete only the
  files they made (Windows' CREATOR OWNER), so the person who dictated can play it; only the service's account may read and delete every file, and
  nobody may list it but the service; SMB encryption on. Files are named by the job's random ID, never
  by a patient's name, and the job in the API holds the file's SHA-256, which the service checks before reading it.
- **Audio is deleted** when its job is accepted or discarded (owner, 2026-11-29: "Drop after insert"; the job of a dictation that becomes lines is accepted when every line is saved or taken away, the
  visit's note included), and an unreviewed job's audio after
  a number of days (a setting, 7 by default), with the job marked expired. Transcripts live only in the API's job until accepted, then in the
  note they became.
- **Untrusted input** (CLAUDE.md): the service refuses a file that is not a WAV of the expected format, is larger than the bound (the speech
  layer's limit, 30 minutes by default; 90 for ambient), has a name that is not a job ID, or lies outside the dictation folder; the reason is
  logged with the job ID only.
- **Logs and errors carry job IDs only,** never names, transcripts or audio (common rules, patient data).
- **The Anthropic API key** is in the OpenPMS API's key store, never in a file or the repository, and never on the transcription host or a
  workstation. The API makes every Anthropic call, so one component holds the key and falls under the agreement with Anthropic.
- **The service authenticates to the API with its certificate** as a registered Service client; the API checks on every request that the
  service may claim and post speech jobs, and that a user may see only their own jobs (and a provider's assistant those the office allows).
  No security by obscurity (common rules): nothing rests on the folder's name or the job IDs being unknown.
- **Nothing phones home** (`NoHqTests`): the workstation calls only the API and the share; the service calls only the API and the share;
  the API alone calls Anthropic's API, when the office has turned drafts on.

## 11. What the OpenPMS API must serve

A **speech** part in the OpenPMS API specification (the API's own repository designs and builds it; the program follows its pin):

- **Jobs:** create (kind, patient, place, author, file name and SHA-256), get, list mine, list the queue, claim with a lease (the service),
  post the transcript or a failure (the service), accept or discard (the author), retry, expire; each change an event on the event stream.
- **Live phrases:** a short request with the audio itself (bounded to a few seconds), relayed to the claiming service over the event
  stream, answered with the transcript; the workstation's perio reader does the rest.
- **Settings:** the practice's dictation settings that are not per workstation (summaries on or off, ambient on or off and its appointment
  types, retention days, the consent text), entries of the API's settings catalog (part Speech), edited in Setup > Chart > Dictation like the
  API's other settings in their feature's setup ([api-practice-settings.md](api-practice-settings.md)).
- **Drafts:** a draft of a job's kind from its transcript (summary, template, treatment plan, completed procedure, next steps, lab slip,
  prescription, medical history, document, ambient note): the API calls Anthropic's API with that kind's schema and the practice's
  lists, stores the draft on the job and returns it; refused while drafts are off.
- **Permissions:** who may dictate, who may review whose jobs, and the Service client's right to claim and post jobs.
- **The consent record** for ambient recording, per patient.

**Added on 2026-12-21** (specification `692de98` and `4078a5a`; to be built in the API's implementation and the transcription service):

- **The provider speaking** on a job (`SpeechJobCreate.ProvNum`, Feature `SpeakingProvider`): an assistant is often the one signed in.
- **The transcription host's state** (`postSpeechTranscriberState` by the service, `getSpeechTranscriber` by the screens): ready, loading,
  paused for another program, or offline once the API stops hearing from it; GPU or CPU; the model; the version.
- **Providers' devices** (`listSpeechDevices`, `setSpeechDevices`): whose each microphone and button device is, and what each button does.
- **Two settings** in the catalog's Speech part: `Speech.Enabled` and `Speech.DictationFolder`. The API never opens the folder.

## 12. Tests

- **The pipeline with a fake engine and a fake API:** a job created, claimed, transcribed, posted and accepted; cancel and discard at each
  step; the host off (jobs wait); a lease that expires (another claim takes it); the audio deleted at each end; the UI thread never blocked.
- **The readers:** tables of spoken forms to written results for perio, existing conditions and measurements, in each tooth numbering, with
  the benchmark's error forms ("two" for "tooth", "445", "ammo", "buckle") read correctly and the unreadable marked.
- **The service's own tests** are in its repository.
- **Buttons and devices:** a fake button device and microphone: each mode started, ended and switched; the same key from another keyboard
  ignored; devices of two providers refused; no patient selected; a window in the way; the host busy or off.
- **Structured drafts:** a fake API's drafts operation answering the schemas; Open PMS's checks refusing an invalid tooth, missing surfaces, an extracted
  tooth, a code not in the list; a code computed from the facts compared with the model's.
- **Untrusted input:** a wrong hash, a wrong format, too long, a name that is not a job ID, a path outside the folder: each refused with its
  reason.
- **Privacy:** the drafts request the program makes carries the transcript and the job, never the patient's name, birth date or chart
  number (what the API then sends to Anthropic is tested on the API's side); logs carry job IDs only; `NoHqTests` passes.

## 13. Packages

**The order** (owner, 2026-12-21, "Perio, observations, treatment"): SCRIBE-1, SCRIBE-5, SCRIBE-2, SCRIBE-3, SCRIBE-4, then the rest. The numbers
stay as they were.

| Package | What | Needs |
|---|---|---|
| SCRIBE-0 | Whisper.net, the speech layer and the benchmark (**done** 2026-11-29; the packages and the layer **removed** 2026-12-21, the benchmark's tool in `scribe-speech-to-text`; 13.1) | |
| SCRIBE-1 | Recording to the share, dictation jobs through the API, the Dictate button and bar, the review panel, My dictations, Setup > Chart > Dictation; plain transcripts into the notes of Edit Procedure, Group Note and Append Note; the providers' microphones and button devices, with the Note button (8.1 to 8.3, 8.8). First: the devices tried (8.3). With it: SCRIBE-0's layer removed and ScribeBench moved (section 4; done), and the benchmark run with real voices | The transcription service (built in its repository); section 11's additions |
| SCRIBE-5 | (**built**, [port note](../port-notes/SCRIBE-5b.md)) Live perio (8.4): the dental prompt and normalising, the perio reader, the commands and the Perio button, with Windows speech recognition kept as the second way | SCRIBE-1; the API's live phrases (built) |
| SCRIBE-2 | Observations on the tooth chart, live (8.5): the Chart's Dictation tab, the conditions reader and the Observations button; endodontic measurements | SCRIBE-5 |
| SCRIBE-3 | (**built**, [port note](../port-notes/SCRIBE-3.md)) Summaries and note templates: drafts through the OpenPMS API's Claude call, off until turned on | SCRIBE-1; the API's drafts operation |
| SCRIBE-4 | (**built**, [port note](../port-notes/SCRIBE-4b.md)) Treatment plans and completing procedures: structured drafts, Open PMS's checks, the per-item review and the Treatment button (8.6); the request's context sends each procedure code with its `CodeNum` and `TreatArea` (the API refuses these two kinds otherwise, specification `244d468`) | SCRIBE-2, SCRIBE-3 |
| SCRIBE-6 | (**built**, [port note](../port-notes/SCRIBE-6.md)) Next steps, lab slips, medical history flags ([design](scribe-orders-documents-visits.md)) | SCRIBE-3 |
| SCRIBE-7 | (**built**, [port note](../port-notes/SCRIBE-7.md)) Claim narratives, referral letters, the after-visit summary for the patient (from the chart, so it needs no recording) | SCRIBE-3 |
| SCRIBE-8 | (**built**, [port note](../port-notes/SCRIBE-8.md)) Ambient recording for consultations: consent, the indicator, the narrative note | SCRIBE-3; the API's consent record |

Each gets its own design section before code, its tests, a how-to guide with screenshots, and a gallery for every window it adds or changes.

### 13.1 SCRIBE-0: the packages, the program's layer and the benchmark (removed)

> **Removed on 2026-12-21** (section 4; [port note](../port-notes/SCRIBE-0.md)): none of the packages, files, projects and settings named in this
> section is in this repository any more. ScribeBench is in `scribe-speech-to-text`. The section is kept as the record of what was built.

As built on 2026-11-29; its references to sections and to SCRIBE-1 to SCRIBE-4 are those of the design of that day (the engine is now
section 4, the model section 5). The runtimes it leaves out of the program's release were to ship with the transcription service; since 2026-12-21 that is
a Rust program of its own (section 4). What follows records what was built.

Nothing user-visible: no window, no setting, no how-to guide (SCRIBE-1 adds them). Port note: [SCRIBE-0](../port-notes/SCRIBE-0.md).

**The packages** (nuget.org, newest stable on 2026-11-29: 1.9.1 of all three, MIT; licences checked in each `.nuspec`):

- **Whisper.net** (managed) in `OpenPmsDentalBusiness`, which holds the layer, so every project that references the business library gets it in
  its lock file. It brings `Microsoft.Extensions.AI.Abstractions` (MIT), which Whisper.net 1.9.1 asks for at 10.2.0, the version it was built and
  tested against; 10.2.0 has no dependency on .NET 10. The newest stable is 11.0.1, a major version above, of the library whose experimental
  speech-to-text interface Whisper.net implements, so it is not pinned higher (an exception to "newest stable" for the owner to confirm; it
  moves with Whisper.net). Both files ship with the program, since every program that loads the business library lists them in its
  `.deps.json`: they go on `tools\Build-Release.ps1`'s allow-list, in THIRD-PARTY-NOTICES.txt (component Whisper.net, and the .NET libraries)
  and in `tests\ReleaseFlowTests\PackageFilesTests` (the components, and the counts of package files). Whisper.net.dll contains a model
  downloader (`WhisperGgmlDownloader`) that the program never calls.
- **Whisper.net.Runtime** (the CPU build) and **Whisper.net.Runtime.Vulkan**, native, with **Whisper.net.Runtime.Metal**, which
  Whisper.net.Runtime names as a dependency (macOS only; no file of it is copied). Their own build files copy every platform's files,
  Linux, x86 and arm64 included, and a project's copied files reach every project that references it, so the 27 test projects that
  reference the program would each get them. Instead a project that needs them sets `ODWhisperRuntimes`, and `Directory.Build.targets`
  references both packages without their build files and copies only their `win-x64` files after the build: the CPU files to
  `runtimes\win-x64\`, the Vulkan files to `runtimes\vulkan\win-x64\`, the folders Whisper.net's loader looks in. The packages hold their
  native files in `build\` only (no `runtimes\` assets), so `ExcludeAssets="all"` and `PrivateAssets="all"` keep every file and the packages
  themselves from the projects that reference these; `GeneratePathProperty` gives each package's folder; the copy skips unchanged files and
  records them as the build's own (`FileWrites`), so a clean or incremental build keeps them right. The program, `tools\ScribeBench` and
  `tests\SpeechTests` set it; `PackageFilesTests` lists the three runtime packages as shipping no file.
- **Not shipped yet:** a release leaves the `runtimes\` folder out (`Build-Release.ps1` names that one folder, with its reason, as not
  shipped until SCRIBE-1, in its scan of the Release output, which otherwise refuses every sub folder but `Helper32\`), because
  the release channel and UpdateFileCopier carry only the top of the program folder and its one level of special folders, and dictation has no
  screen before SCRIBE-1. SCRIBE-1 ships the runtimes with the model: the release channel learns the nested folders, or the runtimes move to
  one folder level that it carries.
- **Built from published source:** the native files are built by the Whisper.net repository's own GitHub Actions workflow ("CD (Native +
  dotnet)", `release.yml`, which runs `windows-native-build.yml` and `windows-vulkan-native-build.yml` and packs and pushes the packages)
  from whisper.cpp at the commit its `whisper.cpp` submodule pins. Version 1.9.1 is the run of 2026-06-01 at Whisper.net commit
  `98278acc` (the commit each `.nuspec` names), which pins whisper.cpp v1.8.5 (`f24588a2`, 2026-05-29). whisper.cpp is at v1.9.6 today:
  the stable package trails upstream by about six months, not weeks (section 2); dictation needs no newer feature.
- **Offline folder:** fetched from nuget.org into the offline package folder like every package (od-tools\downloads\scribe0-whisper-net-20261129:
  SOURCES.txt, SHA256SUMS.txt, MANIFEST.txt with `dotnet nuget verify --all` of each); pinned in `Directory.Packages.props`, locked in each
  project's `packages.lock.json`; listed in [building.md](../develop/building.md).

**The layer** (`OpenPmsDentalBusiness/Speech/`, `#nullable enable`, C# 8):

- `ISpeechEngineFactory.LoadAsync(modelPath, SpeechDevice preference, CancellationToken)` returns an `ISpeechEngine`, a loaded model.
  `SpeechDevice.GpuThenCpu` tries the Vulkan runtime with the GPU and falls back to the CPU; `SpeechDevice.Cpu` uses the CPU only. The GPU is
  whisper.cpp's Vulkan device 0 unless the caller names another (`gpuDevice`; the order of the devices is the Vulkan driver's, so SCRIBE-1
  lets the administrator choose by name). The engine reports what it got: `Backend` (Gpu or Cpu), the GPU's name as whisper.cpp reports it,
  why it fell back to the CPU, and the model's type, so a window can say "running on the CPU, may be slow". The fallback: when the Vulkan
  build does not load (no Vulkan driver), Whisper.net loads the CPU build; when it loads but finds no GPU, whisper.cpp runs the model on the
  CPU inside the Vulkan build.
- `ISpeechEngine.TranscribeAsync(ReadOnlyMemory<float> samples, SpeechOptions options, CancellationToken)` returns
  `IAsyncEnumerable<SpeechSegment>` (text, start, end, probability), one segment as soon as whisper.cpp has it. The samples are 16 kHz mono
  in [-1, 1]; `SpeechAudio.FromPcm16` converts 16-bit PCM. `SpeechOptions`: language (default `en`), prompt, threads. Decoding is
  whisper.cpp's default for every model (greedy, its temperature fallback, no flash attention), so the benchmark compares models alike. Cancelling the token
  stops whisper.cpp at its next callback and ends the sequence with `OperationCanceledException`. `Dispose` frees the model.
- **Off the UI thread:** the model loads on the thread pool, and whisper.cpp runs on a pool thread that hands segments over through a channel,
  so a caller on the UI thread awaits and never blocks; no `.Result` or `.Wait()`.
- **Untrusted input:** the model path must be an existing file of a bounded size (`SpeechLimits`, the default 4 GiB) that starts with
  whisper.cpp's model magic; the audio length is bounded (default 30 minutes) and every sample must be finite; the language is two or three
  lower-case letters; the prompt is bounded (default 1,000 characters) with control characters removed (whisper.cpp itself keeps only the
  last 224 tokens of a prompt, without saying so; SCRIBE-2 keeps the dental prompt under that). A refused input throws
  `SpeechEngineException` with the reason, and the reason is logged; nothing reaches the native code. The limits are a `SpeechLimits` object
  with these defaults, so SCRIBE-1 can make them settings.
- **No network:** the layer never calls Whisper.net's model downloader (`WhisperGgmlDownloader`) or any HTTP client; a test reads the
  layer's source for it, and `NoHqTests` still passes.
- **Process-wide choice:** Whisper.net loads its native library once per process and keeps the choice in its own static `RuntimeOptions`;
  the layer adds no static state of its own. The factory sets the order (Vulkan, then CPU; or CPU alone) before the first load and reads back
  what Whisper.net loaded. After that, `Cpu` on the Vulkan build turns the GPU off for that model, and `GpuThenCpu` on the CPU build runs on
  the CPU with the reason given. The program keeps one factory; the benchmark runs each backend in its own process, and the tests that load the
  native library run one at a time (`[DoNotParallelize]`).
- **A fake engine for tests** (`tests\SpeechTests`): scripted segments with delays, an error at a chosen segment, cancellation.

**The benchmark** (`tools\ScribeBench`, a console program, x64, in the solution so every build compiles it; not shipped):

- `ScribeBench audio <folder>`: writes the corpus, about 60 synthetic dental dictation sentences (tooth numbers, surfaces, quadrants, millimetre
  values, probing depths, mobility and furcation grades, common clinical abbreviations such as MOD, DO, SRP, PFM, RCT, BWX and FMX, with no
  CDT code or descriptor text) spoken by Windows speech synthesis (System.Speech, every installed voice in turn) as 16 kHz 16-bit mono WAV
  files. Each sentence has a spoken form, which the synthesiser reads (letters spelt "M O D", numbers in words, as a clinician says them), and a
  written reference, which the transcript is scored against.
- `ScribeBench run --models <folder> --audio <folder> --out <file>`: for each model file, each backend (GPU through Vulkan, CPU) and each
  prompt (none, the dental prompt), a child process `ScribeBench one ...` at below-normal priority, one at a time, loads the model,
  transcribes one warm-up clip that is not counted (the Vulkan build compiles its shaders on the first one), then every sentence, one clip
  at a time as dictation would send it. Every model gets the same settings: language `en`, 8 threads, whisper.cpp's default decoding.
  Measured: the load time; the real-time factor (the transcription time of all clips over their audio length, without the load; under 1
  keeps up with speech) and the latency of a clip (median and slowest, the wait after the speaker stops, which matters more for push to talk,
  as whisper.cpp pads a short clip to 30 seconds); the child's peak working set and private bytes at its end and, on the GPU, the most
  dedicated GPU memory the child used (sampled by the parent with `nvidia-smi` where the GPU is NVIDIA, else the device buffers whisper.cpp
  reports); the word-error rate over all words and over the dental terms, with a 95% bootstrap interval over the clips. The dental-term error
  rate aligns the whole transcript with the whole reference (word-level Levenshtein) and counts the tagged reference words (tooth numbers,
  surfaces, abbreviations, quadrants, millimetre values) that are not matched exactly. Reference and transcript are normalised alike (case,
  punctuation, number words to digits, spelt letters joined, "millimetres" and "mm" alike); the normaliser is fixed and unit-tested before the
  first run. Accuracy is measured on the GPU with and without the prompt; the CPU runs measure speed and confirm the accuracy with the
  prompt, both on the CPU build and, for the recommended model, on the Vulkan build with the GPU off (the fallback a computer without a usable
  GPU gets). The machine is shared with other builds: each run records the CPU load before it starts, and the decisive configurations (the
  recommended default and the next candidate) run three times, reported as the median. Each model file's SHA-256 is computed and compared with
  the one Hugging Face lists.
- **The prompt** is written for the purpose, not built from the corpus: the kinds of words a dental note uses (tooth numbers, surface names,
  quadrants, millimetres, common abbreviations), no CDT text. It shares words with the corpus, as any dental prompt would, so it shows the
  prompt's effect at best; SCRIBE-2 builds the real one from the office's terms.
- **Models:** downloaded by the operator from whisper.cpp's model repository on Hugging Face (`ggerganov/whisper.cpp`, the official ggml
  files) into a folder outside the repository; never committed. Candidates: large-v3-turbo (full, q8_0, q5_0), large-v3 (full, q5_0), medium
  (full), small (full, q5_1). The report lists each file's SHA-256 for SCRIBE-1's check.
- **Results:** [the benchmark report](../reports/2026-11-29-scribe-benchmark.md) (in the reports index), with the test computer described by its parts only (no
  office's computer is named or described), every
  measurement, the decisive runs repeated, and the recommended default (the most accurate model that keeps up with speech on the GPU) with the
  CPU fallback's behaviour; section 3 takes its sizes and the default. Synthetic speech is cleaner than a person's, so the numbers rank the
  models; SCRIBE-2 measures with the prompt and the normalising against this baseline.

**Tests** (`tests\SpeechTests`, `[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]`, no database; the classes that load the native
library `[DoNotParallelize]`): the benchmark's normaliser and scoring (fixed cases); the layer with the fake engine
(segments in order as they come, cancel, an error mid-way, the UI thread never blocked: a single-threaded synchronisation context stays
responsive while a slow engine runs); the input checks (missing model, wrong magic, too large, bad audio, bad language, prompt cleaned); the
package wiring (Whisper.net.dll beside the tests, the CPU and Vulkan `win-x64` runtime files in their `runtimes` folders, x64, and no other
platform's files, macOS's Metal file included; the same in the program's output when it is built); no downloader in the layer; the release
script's skip of the `runtimes\` folder (`tests\ReleaseFlowTests`); and an engine test that runs only when
`OPMS_SCRIBE_MODEL` names a model file, transcribing one synthetic sentence made with Windows speech synthesis.

## 14. The owner's decisions

Recorded in [owner-questions.md](../decisions/owner-questions.md), "The CRM and scribing designs" (2026-11-29) and "Scribing redesigned"
(2026-11-30):

1. **Hardware** (2026-11-29): "GPUs available". Superseded by 6: one computer has the GPU.
2. **What is recorded** (2026-11-29): dictation only. Superseded by 8: hybrid.
3. **Summaries** (2026-11-29): "Will use Anthropic API" (section 7).
4. **Audio** (2026-11-29): dropped after insert (section 10: deleted when the job is accepted or discarded).
5. **Installing the model** (2026-11-29): "Should be part of the setup for openPMS". Superseded by 6: the model is installed with the
   transcription service, on the one computer that runs it.
6. **The transcription host** (2026-11-30): one computer with a GPU serves the practice: "On each workstation, it only records and save
   the recordings to the samba share and have metadata in API. Then a separate program on [that computer] calls API and retrieves
   recording. Then speech to text. Then Anthropic API to summarize." (section 2)
7. **Structured uses** (2026-11-30): "Scribing has a few uses: perio charting -> this inputs structured data into openpms. Treatment plan
   too how to go from speech to structured data into openPMS" (sections 1, 6 and 7).
8. **Dictation and ambient** (2026-11-30): "I think hybrid makes sense." (sections 1 and 9)
9. **Voice perio charting** (2026-11-29): "Move to Whisper later" (SCRIBE-5).
10. **The transcription host does one thing** (2026-11-30): "Keep the program in this computer simple, all it does is process the speech to
    text queue". The readers run in Open PMS on the workstation; Claude's drafts are made by the OpenPMS API (sections 2, 6, 7 and 10).
11. **Quote-checked drafts** (2026-12-19): "Confirm" (section 7; the review's mark, section 8).
12. **Fast output for the chairside kinds** (2026-12-19): "Confirm" (section 7).
13. **The model** (2026-12-19): "Opus 5.5 only" (section 7): no cheaper model is measured.
14. **Cached instructions and lists; when** (2026-12-19): "Confirm; after 0.5.1 (Recommended)" (section 7; SCRIBE-1 starts after
    release 0.5.1).
15. **How findings are coded** (2026-12-19): "Use CDT code and human language" (section 7.1: no diagnosis code from dictation).
16. **A finding with no treatment planned** (2026-12-19): "Both" (a condition on the chart and a line in the clinical note).
17. **A diagnosis code required?** (2026-12-19): "No, need CDT because that's what claims send" (every item has its CDT code).
18. **"Completed" with no planned procedure** (2026-12-19): "This is an observation. Record it as a state in the chart." (existing work,
    never billed).

Of 2026-12-21, as cards after the screens were described ([owner-questions.md](../decisions/owner-questions.md), "The scribing screens"):

19. **The transcription service** is Rust, in its own repository (sections 2 and 4; its own decision record).
20. **The worn microphone's buttons** start perio, observations or treatment; the microphone and the buttons are likely two devices (8.3).
21. **A mode button:** "Press on, press off".
22. **On a press:** "Open the right place", for the selected patient.
23. **Which provider:** each doctor has their own assigned microphone and buttons (8.3).
24. **Which room:** "Connect in each room".
25. **Observations:** "Live, recording optional" (8.5); superseded: one recording read afterwards.
26. **The order:** "Perio, observations, treatment" (section 13).
27. **The host's status:** "Yes" (section 11).
28. **Dictate's first windows:** Edit Procedure, Group Note and Append Note.
29. **The audio** goes from each workstation directly to the domain's file share; what describes it is in the API (section 2).
30. **SCRIBE-0's layer** is removed and its tool moved to `scribe-speech-to-text` (section 4). **Staff's recordings** of the synthetic
    scripts are for "Testing and tuning": they are asked for that agreement, including that tuning may run on a rented cloud GPU, before
    recording; the recordings hold no patient data, are labelled by number and are in no repository.

## 15. Questions for the owner

**Answered (owner, 2026-11-30, as cards).** The office's own answers (its agreement with Anthropic, its transcription computer, its
microphones) are in its private records; for the product they mean:

1. **The default model is large-v3 q5_0** (section 5).
2. **Unreviewed audio is deleted after 7 days** by default (a setting; section 10).
3. **The Claude packages are built in order** (SCRIBE-3 on), still off until the office turns them on (section 7).
4. **SCRIBE-1 supports handheld dictation microphones** with record and stop buttons first (since 2026-12-21 also worn ones with buttons,
   8.3); headsets and foot pedals map to the same
   actions through the shortcut and are tested in a later package.
5. **Ambient recording is offered by default on** consultations, new-patient exams and emergency or limited exams, when the office turns
   it on (a setting; section 9).
6. **The transcription host is planned as on in office hours with light other use**, so section 3's speeds are the plan; the service
   still reports each job's wait and run time.
7. **The API's speech part is requested now** (section 11), so the API side designs it in parallel with this review.

Settled in the office's own records (2026-11-30): its consent wording for ambient recording (a setting the office writes; its draft
awaits legal review) and the server that holds its dictation folder. No question for the owner is open. Which microphone and button
devices to recommend waits for trying them (8.3).

## 16. Sources

- [whisper.cpp](https://github.com/ggml-org/whisper.cpp) (MIT) and its [releases](https://github.com/ggml-org/whisper.cpp/releases).
- [Whisper](https://github.com/openai/whisper) (OpenAI; code and model weights under MIT).
- [Whisper.net](https://www.nuget.org/packages/Whisper.net) and
  [Whisper.net.Runtime.Vulkan](https://www.nuget.org/packages/whisper.net.runtime.vulkan) (MIT); its
  [repository](https://github.com/sandrohanea/whisper.net), which builds the native runtimes from whisper.cpp at a pinned commit.
- Anthropic: [structured outputs](https://platform.claude.com/docs/en/build-with-claude/structured-outputs) and the
  [Files API's supported types](https://platform.claude.com/docs/en/build-with-claude/files) (text, images and documents: the Messages API
  takes no audio, so transcription stays with Whisper).
