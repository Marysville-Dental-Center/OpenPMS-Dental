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

### 8.1 SCRIBE-0: the packages, the program's layer and the benchmark

Nothing user-visible: no window, no setting, no how-to guide (SCRIBE-1 adds them). Port note: `docs/port-notes/SCRIBE-0.md` (written with the package).

**The packages** (nuget.org, newest stable on 2026-11-29: 1.9.1 of all three, MIT; licences checked in each `.nuspec`):

- **Whisper.net** (managed) in `OpenPmsDentalBusiness`, which holds the layer. It brings `Microsoft.Extensions.AI.Abstractions` (MIT;
  Whisper.net asks for 10.2.0, which has no dependency on .NET 10 and is not pinned higher, so the version is the one Whisper.net was built
  against). Both files ship with the program, since every program that loads the business library lists them in its `.deps.json`: they go on
  `tools\Build-Release.ps1`'s allow-list and in THIRD-PARTY-NOTICES.txt.
- **Whisper.net.Runtime** (the CPU build) and **Whisper.net.Runtime.Vulkan**, native, with **Whisper.net.Runtime.Metal**, which
  Whisper.net.Runtime names as a dependency (macOS only; no file of it is copied). Their own build files copy every platform's files,
  Linux, x86 and arm64 included, and a project's copied files reach every project that references it, so the 27 test projects that
  reference the program would each get them. Instead a project that needs them sets `ODWhisperRuntimes`, and `Directory.Build.targets`
  references both packages without their build files and copies only their `win-x64` files after the build: the CPU files to
  `runtimes\win-x64\`, the Vulkan files to `runtimes\vulkan\win-x64\`, the folders Whisper.net's loader looks in. The program,
  `tools\ScribeBench` and `tests\SpeechTests` set it.
- **Not shipped yet:** a release leaves the `runtimes\` folder out (`Build-Release.ps1` names it as not shipped until SCRIBE-1), because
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
  `SpeechDevice.GpuThenCpu` tries the Vulkan runtime with the GPU and falls back to the CPU; `SpeechDevice.Cpu` uses the CPU only. The engine
  reports what it got: `Backend` (Gpu or Cpu), the GPU's name as whisper.cpp reports it, and the model's type, so a window can say "running on
  the CPU, may be slow".
- `ISpeechEngine.TranscribeAsync(ReadOnlyMemory<float> samples, SpeechOptions options, CancellationToken)` returns
  `IAsyncEnumerable<SpeechSegment>` (text, start, end, probability), one segment as soon as whisper.cpp has it. The samples are 16 kHz mono
  in [-1, 1]; `SpeechAudio.FromPcm16` converts 16-bit PCM. `SpeechOptions`: language (default `en`), prompt, threads. Cancelling the token
  stops whisper.cpp at its next callback and ends the sequence with `OperationCanceledException`. `Dispose` frees the model.
- **Off the UI thread:** the model loads on the thread pool, and whisper.cpp runs on a pool thread that hands segments over through a channel,
  so a caller on the UI thread awaits and never blocks; no `.Result` or `.Wait()`.
- **Untrusted input:** the model path must be an existing file of a bounded size (`SpeechLimits`, the default 4 GiB) that starts with
  whisper.cpp's model magic; the audio length is bounded (default 30 minutes) and every sample must be finite; the language is two or three
  lower-case letters; the prompt is bounded (default 1,000 characters) with control characters removed. A refused input throws
  `SpeechEngineException` with the reason, and the reason is logged; nothing reaches the native code. The limits are a `SpeechLimits` object
  with these defaults, so SCRIBE-1 can make them settings.
- **No network:** the layer never calls Whisper.net's model downloader (`WhisperGgmlDownloader`) or any HTTP client; a test reads the
  layer's source for it, and `NoHqTests` still passes.
- **Process-wide choice:** Whisper.net loads its native library once per process and keeps the choice (its `RuntimeOptions`); the factory
  sets the order (Vulkan, then CPU; or CPU alone) before the first load and reads back what was loaded. A second preference in the same process
  is refused with a reason, except `Cpu` after a Vulkan load, which turns the GPU off for that model. The benchmark runs each backend in its own
  process.
- **A fake engine for tests** (`tests\SpeechTests`): scripted segments with delays, an error at a chosen segment, cancellation.

**The benchmark** (`tools\ScribeBench`, a console program, x64, in the solution so every build compiles it; not shipped):

- `ScribeBench audio <folder>`: writes the corpus, about 40 synthetic dental dictation sentences (tooth numbers, surfaces, quadrants, millimetre
  values, probing depths, mobility and furcation grades, common clinical abbreviations such as MOD, DO, SRP, PFM, RCT, BWX and FMX, with no
  CDT code or descriptor text) spoken by Windows speech synthesis (System.Speech, every installed voice in turn) as 16 kHz 16-bit mono WAV
  files, with each sentence's reference text.
- `ScribeBench run --models <folder> --audio <folder> --out <file>`: for each model file, each backend (GPU through Vulkan, CPU) and each
  prompt (none, the dental prompt), a child process `ScribeBench one ...` at below-normal priority, one at a time, loads the model and
  transcribes every sentence. Measured: the load time; the real-time factor (transcription time over audio length; under 1 keeps up with
  speech); the child's peak working set and, on the GPU, the device buffers whisper.cpp reports; the word-error rate over all words and over the
  dental terms (tooth numbers, surfaces, abbreviations, quadrants, millimetre values), after the same normalising of the reference and the
  transcript (case, punctuation, number words to digits, spelt letters joined). Accuracy is measured on the GPU with and without the prompt; the
  CPU run measures speed and confirms the accuracy with the prompt. Each model file's SHA-256 is computed and compared with the one Hugging
  Face lists.
- **Models:** downloaded by the operator from whisper.cpp's model repository on Hugging Face (`ggerganov/whisper.cpp`, the official ggml
  files) into a folder outside the repository; never committed. Candidates: large-v3-turbo (full, q8_0, q5_0), large-v3 (full, q5_0), small
  (full, q5_1).
- **Results:** `docs/reports/2026-11-29-scribe-benchmark.md`, with the hardware, every
  measurement, the decisive runs repeated, and the recommended default (the most accurate model that keeps up with speech on the GPU) with the
  CPU fallback's behaviour; section 3 takes its sizes and the default. Synthetic speech is cleaner than a person's, so the numbers rank the
  models; SCRIBE-2 measures with the prompt and the normalising against this baseline.

**Tests** (`tests\SpeechTests`, `[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]`, no database): the layer with the fake engine
(segments in order as they come, cancel, an error mid-way, the UI thread never blocked: a single-threaded synchronisation context stays
responsive while a slow engine runs); the input checks (missing model, wrong magic, too large, bad audio, bad language, prompt cleaned); the
package wiring (Whisper.net.dll beside the tests, the CPU and Vulkan `win-x64` runtime files in their `runtimes` folders, x64, and no other
platform's files; the same in the program's output when it is built); no downloader in the layer; and an engine test that runs only when
`OPMS_SCRIBE_MODEL` names a model file, transcribing one synthetic sentence made with Windows speech synthesis.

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
