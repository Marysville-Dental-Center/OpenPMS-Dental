# Scribing with a local speech-to-text model

Owner decision of 2026-11-26 ([roadmap.md](../roadmap.md), "Scribing with a local speech-to-text model"): "add some scribing features with
OSS voice-to-text local model".

> **Status (2026-11-29): draft for the owner's review.** Nothing is built. Questions in section 9; packages in section 8.

## 1. What it does

- **Dictation into the program's notes:** a provider or assistant speaks, the program writes the words into the note being edited:
  procedure notes, clinical notes in the Chart, commlog entries, treatment plan notes, and the perio chart's notes.
- **Reviewed before it is saved:** the transcript appears in an editable box as it is recognised; the user corrects it and presses
  **Insert**. Nothing is filed without that.
- **Local only:** an open-source speech-to-text model runs on the workstation. No audio and no text leaves the computer, and the program
  makes no network call for it (`NoHqTests`).
- **Off until the office turns it on,** and only on the workstations where the model is installed.

Not in this design: summarising a visit into a structured note (that needs a language model, not a speech model; question 3), and voice
commands (see 1.1).

### 1.1 The existing voice perio charting stays

Voice perio charting (`OpenPmsDental/UI/Voice/VoiceController.cs`, `FormPerioVoice`) uses Windows speech recognition (`System.Speech`)
with a fixed grammar of commands ("tooth 3", "probing 3 2 3", ...). It recognises commands, not free speech, and it works today, so it is
kept as it is (CLAUDE.md, "Nothing is cut"). Moving it onto the new engine later is question 6.

## 2. The engine

- **whisper.cpp** (MIT licence), the C/C++ implementation of OpenAI's Whisper models (whose code and weights are MIT-licensed too). Native
  64-bit, runs on the CPU (AVX2) and, where the workstation has one, a GPU through Vulkan (any vendor) or CUDA (NVIDIA).
- **Built from source:** whisper.cpp goes in `third-party/` as a submodule at a released tag, built by the project's build into
  `whisper.dll` (x64) with a thin P/Invoke layer of the program's own (`OpenPmsDentalBusiness/Speech/`), as PDFsharp is built from source
  (CLAUDE.md, "Open all the way down"; "a vendor's native 64-bit interface first"). The .NET wrapper Whisper.net (MIT) is the alternative if
  its native runtime can be built from source the same way; the thin layer is preferred because the program needs only a few calls
  (load a model, transcribe a buffer with a prompt, stream partial results).
- **On a background thread:** transcription never blocks the UI thread (CLAUDE.md, "C#"); the window shows partial results as they come and
  can be cancelled.
- **The newest stable release** of whisper.cpp when the package is built, recorded in THIRD-PARTY-NOTICES.txt with its licence.

## 3. The model

Whisper models in whisper.cpp's format, sizes approximately (full precision; the quantised files are roughly a third):

| Model | File | Use |
|---|---|---|
| tiny, base | 75 MB, 142 MB | too inaccurate for clinical notes; tests only |
| small | 466 MB | a fallback for slow computers |
| medium | 1.5 GB | accurate, slow on a CPU |
| large-v3-turbo | 1.6 GB (about 550 MB quantised) | the likely default: close to large-v3's accuracy at several times its speed |
| large-v3 | 2.9 GB | the most accurate, slow without a GPU |

- **Chosen by measurement, not guess** (CLAUDE.md, "Measure before tuning"): package SCRIBE-0 times each candidate on representative
  workstation hardware (a CPU-only front-desk computer, an operatory computer, one with a GPU) on synthetic dental dictation, and the default
  is the most accurate model that keeps up with speech on the typical computer (question 1).
- **Not in the setup package** (its size): an administrator installs the model on each workstation from **Setup > Dictation**, either from a
  folder the office keeps (a network share, a USB drive) or by downloading it from its official source, a deliberate action the program
  never takes by itself. Either way the file must match the SHA-256 the program lists for each supported model; any other file is refused,
  with the reason in the log (CLAUDE.md, untrusted input).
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
- **Audio is kept in memory only** and dropped when the transcript is inserted or discarded; nothing is written to disk unless the office
  chooses otherwise (question 4).
- Layout grid, the theme's fonts and colours, galleries at 100% and 150% (CLAUDE.md, "UI").

## 6. Consent and privacy

- **Dictation** by staff records only the speaker. **Recording a whole visit** (the patient speaking too) is a different thing: it needs the
  patient's consent and is question 2.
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
| SCRIBE-0 | whisper.cpp built from source, the thin P/Invoke layer, and the benchmark (models, CPU and GPU, word-error rate on dental terms): the measurements that choose the default model |
| SCRIBE-1 | Setup > Dictation (model install with hash check, microphone, push to talk), the Dictation window, the Dictate buttons in the note fields of section 1 |
| SCRIBE-2 | The dental prompt and the normalising, measured against SCRIBE-0's baseline |
| SCRIBE-3 | Only if the owner wants it (question 2): recording a visit, with consent |

Each gets its design section before code, its tests, and a how-to guide with screenshots.

## 9. Questions for the owner

1. **Hardware:** do the workstations where staff would dictate have a GPU, or should the default model be the one that keeps up on a
   CPU alone (likely large-v3-turbo quantised, confirmed by SCRIBE-0)?
2. **Visit recording:** dictation only (recommended to start), or also recording a whole visit with the patient's consent, transcribed for
   the provider to edit?
3. **Summaries:** should a later package turn a transcript into a structured note (findings, treatment, plan)? That needs a local language
   model as well, a larger download and a design of its own.
4. **Audio:** dropped as soon as the transcript is inserted (recommended), or kept with the note for a time the office sets?
5. **Installing the model:** from a folder the office keeps, from its official download source by an administrator's action, or both
   (recommended: both, each checked against the listed hash)?
6. **Voice perio charting:** keep it on Windows speech recognition (recommended for now), or move it onto the new engine once dictation
   works?

## 10. Sources

- [whisper.cpp](https://github.com/ggml-org/whisper.cpp) (MIT) and its [releases](https://github.com/ggml-org/whisper.cpp/releases).
- [Whisper](https://github.com/openai/whisper) (OpenAI; code and model weights under MIT).
- [Whisper.net](https://www.nuget.org/packages/Whisper.net) (MIT), the .NET wrapper considered in section 2.
