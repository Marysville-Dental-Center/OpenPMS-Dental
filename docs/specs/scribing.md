# Scribing with a local speech-to-text model

Owner decision of 2026-11-26 ([roadmap.md](../roadmap.md), "Scribing with a local speech-to-text model"): "add some scribing features with
OSS voice-to-text local model".

> **Status (2026-11-29): designed; the owner answered its six questions the same day (section 9).** Nothing is built. Packages in
> section 8.

## 1. What it does

- **Dictation into the program's notes:** a provider or assistant speaks, the program writes the words into the note being edited:
  procedure notes, clinical notes in the Chart, commlog entries, treatment plan notes, and the perio chart's notes.
- **Reviewed before it is saved:** the transcript appears in an editable box as it is recognised; the user corrects it and presses
  **Insert**. Nothing is filed without that.
- **Transcription is local:** an open-source speech-to-text model runs on the workstation. No audio leaves the computer, and dictation
  makes no network call (`NoHqTests`). The only outside step is the optional summary (SCRIBE-3), off until the office turns it on.
- **Off until the office turns it on,** and only on the workstations where the model is installed.

Dictation only (owner, 2026-11-29): staff dictate; whole visits are not recorded. Summarising a transcript into a structured note is a
later package through Anthropic's API (section 8, SCRIBE-3; owner: "Will use Anthropic API"), off until the office turns it on; the
transcription itself stays local.

### 1.1 The existing voice perio charting stays

Voice perio charting (`OpenPmsDental/UI/Voice/VoiceController.cs`, `FormPerioVoice`) uses Windows speech recognition (`System.Speech`)
with a fixed grammar of commands ("tooth 3", "probing 3 2 3", ...). It recognises commands, not free speech, and it works today, so it is
kept as it is until dictation works; then a later package moves it onto the new engine (owner, 2026-11-29: "Move to Whisper later";
SCRIBE-4), keeping every command it has.

## 2. The engine

- **whisper.cpp** (MIT licence), the C/C++ implementation of OpenAI's Whisper models (whose code and weights are MIT-licensed too). Native
  64-bit, runs on the CPU (AVX2) and, where the workstation has one, a GPU through Vulkan (any vendor) or CUDA (NVIDIA).
- **Through Whisper.net, a .NET package from NuGet** (owner, 2026-11-29: "If we are redoing the work of whisper.net. Maybe we should
  consider just use it"; .NET packages via NuGet). Whisper.net (MIT) is the maintained .NET binding of whisper.cpp: it already does what the
  program would otherwise write itself, the native layer kept in step with whisper.cpp's changing settings struct (`whisper_full_params`,
  which changes every few months), its tests, and the choice of back end at run time. The packages: **Whisper.net** and its native
  runtimes **Whisper.net.Runtime.Vulkan** (any vendor's GPU) and **Whisper.net.Runtime** (the CPU fallback; it loads them in that order),
  pinned in `Directory.Packages.props`, locked by version and content hash, restored from the offline package folder like every other
  package. Their native libraries are built in the project's own published CI from whisper.cpp's source at a pinned commit, so every
  shipped file has published source (CLAUDE.md, "Open all the way down"). No whisper.cpp source in this repository and no native build here.
- **What it costs:** Whisper.net's bundled whisper.cpp trails upstream releases by weeks (about six at the end of November 2026), and the
  project rests mostly on one maintainer. Neither matters for dictation, which needs no newest feature. If it falls behind badly or stops
  being maintained, the fallback is whisper.cpp itself as a GitHub dependency at a pinned commit (CLAUDE.md, native libraries via GitHub)
  with a short C file of the program's own compiled against its `whisper.h`, exposing flat functions so no whisper.cpp struct is declared
  in C#.
- **The program's own layer** (`OpenPmsDentalBusiness/Speech/`, `#nullable enable`) wraps Whisper.net behind a small interface (load a model,
  transcribe with a prompt, stream segments, cancel), so the screens and tests do not depend on it and the fallback could replace it.
- **On a background thread:** transcription never blocks the UI thread (CLAUDE.md, "C#"); Whisper.net's asynchronous API runs there, and the
  window shows partial results as they come and can be cancelled.
- **Its licence** (MIT, Whisper.net and whisper.cpp) is recorded in THIRD-PARTY-NOTICES.txt with the versions used.

## 3. The model

Whisper models in whisper.cpp's format, sizes approximately (full precision; the quantised files are roughly a third):

| Model | File | Use |
|---|---|---|
| tiny, base | 75 MB, 142 MB | too inaccurate for clinical notes; tests only |
| small | 466 MB | a fallback for slow computers |
| medium | 1.5 GB | accurate, slow on a CPU |
| large-v3-turbo | 1.6 GB (about 550 MB quantised) | the likely default: close to large-v3's accuracy at several times its speed |
| large-v3 | 2.9 GB | the most accurate, slow without a GPU |

- **Chosen by measurement, not guess** (CLAUDE.md, "Measure before tuning"): the dictation workstations have GPUs (owner, 2026-11-29:
  "GPUs available"), so package SCRIBE-0 times the larger models (large-v3-turbo and large-v3, full precision and quantised) with GPU
  acceleration (Vulkan, and CUDA where the GPU is NVIDIA) on synthetic dental dictation, and the default is the most accurate one that keeps
  up with speech; a computer without a usable GPU falls back to the CPU and is told it may be slow.
- **Part of the program's setup** (owner, 2026-11-29: "Should be part of the setup for openPMS"): the setup package carries the default model
  and installs it with the program, so nothing is downloaded. The program checks the installed file against the SHA-256 it lists for the
  model; any other file is refused, with the reason in the log (CLAUDE.md, untrusted input). The setup package grows by the model's size,
  which SCRIBE-0 reports.
- The model's licence (MIT) is shown in Setup and listed in THIRD-PARTY-NOTICES.txt.

## 4. Dental vocabulary

- **A prompt** given to the model with each transcription: the office's own terms, built from what the program already has (procedure
  code abbreviations the office uses, provider names, the tooth numbering system in use, surface letters), so the model expects them. No
  CDT descriptor text (the project's copyright rule).
- **Normalising after recognition**, in tested code without a window: "tooth number fourteen" to "#14", "mesial occlusal distal" to "MOD",
  quadrants and sextants, numbers as digits, units (mm), the office's tooth numbering (universal, FDI, Haderup, Palmer) as set in the
  program.
- **Measured:** the SCRIBE-0 benchmark includes a word-error rate on dental terms with and without the prompt and the normalising.

## 5. The window and the microphone

- **Dictation** (an ordinary standalone window, CLAUDE.md "Native UI"), opened by a **Dictate** button beside each note field in 1, or a
  keyboard shortcut. It shows the microphone level, the live transcript in an editable box, **Insert** (into the field it was opened from),
  **Discard** and a pause.
- **Push to talk** (a key held down, or a foot pedal that acts as a key) or toggle, chosen per user; the microphone chosen in Setup >
  Dictation per workstation.
- **Audio is kept in memory only** and dropped when the transcript is inserted or discarded; it is never written to disk (owner,
  2026-11-29: "Drop after insert").
- Layout grid, the theme's fonts and colours, galleries at 100% and 150% (CLAUDE.md, "UI").

## 6. Consent and privacy

- **Dictation** by staff records only the speaker; whole visits are not recorded (owner, 2026-11-29: dictation only).
- **Summaries through Anthropic's API** (SCRIBE-3) send the transcript, patient information, to an outside service: off until the office
  turns it on, with the office's own account, and designed in its own package before it is built (where the call is made from: the
  program or the OpenPMS API, which keeps the key off the workstations; what the office's agreement with the provider must cover).
- The transcript is a note like any other: it goes where the user inserts it, under their name, with the program's usual note history and
  security log.

## 7. Tests

- The pipeline with a fake engine (no model): partial results, cancel, insert, discard, the UI thread never blocked.
- Normalising: a table of spoken forms to written forms for each tooth numbering system.
- Model files: a wrong hash refused, a missing file reported, nothing downloaded without the administrator's action.
- An optional engine test that runs only when a model path is set in the environment (a small model on the build PC), transcribing
  synthetic audio made with Windows speech synthesis from synthetic sentences.

## 8. Packages

| Package | What |
|---|---|
| SCRIBE-0 | Whisper.net with its Vulkan and CPU runtimes from NuGet, the program's own layer over it, and the benchmark (models on the GPU and the CPU, word-error rate on dental terms): the measurements that choose the default model |
| SCRIBE-1 | The model in the setup package with its hash check, Setup > Dictation (microphone, push to talk), the Dictation window, the Dictate buttons in the note fields of section 1 |
| SCRIBE-2 | The dental prompt and the normalising, measured against SCRIBE-0's baseline |
| SCRIBE-3 | Structured note drafts from a transcript through Anthropic's API, reviewed before saving; off until the office turns it on; its own design first |
| SCRIBE-4 | Voice perio charting moved onto the new engine, keeping every command it has |

Each gets its design section before code, its tests, and a how-to guide with screenshots.

## 9. The owner's answers (2026-11-29)

Recorded in [owner-questions.md](../decisions/owner-questions.md), "The CRM and scribing designs":

1. **Hardware:** "GPUs available" (section 3).
2. **What is recorded:** dictation only (section 1).
3. **Summaries:** "Will use Anthropic API" (SCRIBE-3; sections 1 and 6).
4. **Audio:** dropped after insert (section 5).
5. **Installing the model:** "Should be part of the setup for openPMS" (section 3).
6. **Voice perio charting:** "Move to Whisper later" (SCRIBE-4; section 1.1).

## 10. Sources

- [whisper.cpp](https://github.com/ggml-org/whisper.cpp) (MIT) and its [releases](https://github.com/ggml-org/whisper.cpp/releases).
- [Whisper](https://github.com/openai/whisper) (OpenAI; code and model weights under MIT).
- [Whisper.net](https://www.nuget.org/packages/Whisper.net) and
  [Whisper.net.Runtime.Vulkan](https://www.nuget.org/packages/whisper.net.runtime.vulkan) (MIT), the packages of section 2; its
  [repository](https://github.com/sandrohanea/whisper.net), which builds the native runtimes from whisper.cpp at a pinned commit.
