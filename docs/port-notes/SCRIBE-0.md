# Port note: SCRIBE-0, the speech engine's packages, the program's layer and the benchmark

> **Removed on 2026-12-21** (owner: "Remove and move the tool to the new scribe-speech-to-text repo"). Speech is transcribed by a service of its
> own, so nothing in the program used the layer: `OpenPmsDentalBusiness/Speech/` (but its `Readers/`, which came later and stay), the packages,
> `ODWhisperRuntimes`, `tools\ScribeBench` and `tests\SpeechTests` are gone. ScribeBench, its scoring and its tests live in the repository
> `scribe-speech-to-text`. `Whisper.net.dll` and `Microsoft.Extensions.AI.Abstractions.dll`, which v0.2 to v0.5.3 installed, are retired files
> (`ForkReleases.ListRetiredFiles`): never published again, refused by `Build-Release.ps1`, and deleted by the setup on an upgrade. A
> workstation that updates itself over the release channel keeps them until a setup runs there, as with every retired file; nothing loads them
> (`SpeechLayerRetiredTests`). What follows is the record of 2026-11-29.

Design: [scribing.md, section 13.1](../specs/scribing.md#131-scribe-0-the-packages-the-programs-layer-and-the-benchmark-removed) (reviewed once before
the code; the review's findings are applied there). Results: [the benchmark report](../reports/2026-11-29-scribe-benchmark.md). Nothing
user-visible: no window, setting or how-to guide (SCRIBE-1 adds them), so no release note.

## Packages

| Package | Version | Licence | Where |
|---|---|---|---|
| Whisper.net | 1.9.1 | MIT | `OpenPmsDentalBusiness` (the layer); ships with the program |
| Microsoft.Extensions.AI.Abstractions | 10.2.0 (Whisper.net's dependency) | MIT | with Whisper.net; ships |
| Whisper.net.Runtime (CPU) | 1.9.1 | MIT | projects with `ODWhisperRuntimes`: `runtimes\win-x64\` |
| Whisper.net.Runtime.Vulkan | 1.9.1 | MIT | projects with `ODWhisperRuntimes`: `runtimes\vulkan\win-x64\` |
| Whisper.net.Runtime.Metal | 1.9.1 | MIT | Whisper.net.Runtime's dependency; macOS only, no file copied |

- Newest stable on nuget.org on 2026-11-29 (1.9.2-preview1 is a preview). Microsoft.Extensions.AI.Abstractions stays at the 10.2.0 Whisper.net
  asks for, although 11.0.1 is out: Whisper.net 1.9.1 was built and tested against 10.x, whose experimental speech-to-text interface it
  implements (an exception to "newest stable", confirmed by the owner on 2026-11-29: "2 ok").
- Licences read in each package's `.nuspec` (`license type="expression"` MIT for the runtimes, the MIT `LICENSE` file in Whisper.net) and
  Microsoft.Extensions.AI.Abstractions' MIT expression.
- **Built from published source:** the native files are built by the Whisper.net repository's GitHub Actions workflow "CD (Native + dotnet)"
  (`.github/workflows/release.yml`, which calls `windows-native-build.yml` and `windows-vulkan-native-build.yml`, then packs and pushes),
  run 26751458911 of 2026-06-01 at commit `98278acc38ae23590cdfa9859f78f089abae52a7` (the commit each `.nuspec` names), from whisper.cpp
  v1.8.5 (`f24588a272ae8e23280d9c220536437164e6ed28`, its `whisper.cpp` submodule). whisper.cpp is at v1.9.6 now, so the stable package
  trails by about six months (section 2 of the design corrected).
- **Offline folder:** restored from api.nuget.org into a scratch package folder and copied into `od-tools\nuget-packages` (global-packages
  layout); the record is `od-tools\downloads\scribe0-whisper-net-20261129` (SOURCES.txt, SHA256SUMS.txt, MANIFEST.txt with
  `dotnet nuget verify --all`: every package passes, signed by the NuGet.org repository, Microsoft's also by its author). Listed in
  [building.md](../develop/building.md).
- **Lock files:** the business library's new package changes the lock file of every project that references it; the lock files were rewritten
  by one unlocked restore of `OpenDental.Local.slnf`, taken in turn with the build lane, and every later build restores locked.

## What was built

- `Directory.Packages.props`: the three pins. `Directory.Build.targets`: `ODWhisperRuntimes` references the two runtime packages without
  their build files and without passing them on (`ExcludeAssets`, `PrivateAssets` all; `GeneratePathProperty`) and copies only their
  `build\win-x64\*.dll` after the build (`ODCopyWhisperRuntimes`, unchanged files skipped, recorded as `FileWrites`). The packages' own build
  files would copy Linux, x86 and arm64 files too, and to every project that references one that has them. The program, `tools\ScribeBench`
  and `tests\SpeechTests` set it.
- `OpenPmsDentalBusiness/Speech/` (`#nullable enable`, C# 8): `ISpeechEngineFactory`, `ISpeechEngine`, `SpeechSegment`, `SpeechOptions`,
  `SpeechLimits`, `SpeechEngineException`, `SpeechAudio` (16-bit PCM to samples), `SpeechInputChecks` (model file: exists, bounded size,
  ggml magic; audio: not empty, bounded, finite; language; prompt cleaned and bounded; threads), `SpeechPump` (the engine's work on a
  thread-pool thread, segments through a channel, cancellation, waiting for the engine when the caller leaves early), `SpeechLog` (log folder
  `Speech`, never audio or text), `WhisperSpeechEngineFactory` and `WhisperSpeechEngine` (Whisper.net: the runtime order before the first
  load, Vulkan device, the backend read back from whisper.cpp's log lines of the load in `WhisperLoadLog`, one processor per transcription,
  the model freed when the last transcription ends).
- `tools/Build-Release.ps1`: `Whisper.net.dll` and `Microsoft.Extensions.AI.Abstractions.dll` on the allow-list as package files;
  `$NotShippedFolders` names `runtimes`, which the scan of the Release output skips, so a release ships no native runtime until SCRIBE-1.
  THIRD-PARTY-NOTICES.txt: the Whisper.net component (with a note on whisper.cpp and the runtimes) and the .NET libraries' new file.
- `tools/ScribeBench` (console, x64, in the solution, not shipped): `audio`, `run`, `one`, `report`; `Scoring\` holds the corpus, the
  normaliser, the scoring and the WAV reader, which `tests\SpeechTests` links and tests.

## Tests

- `tests\SpeechTests` (new; `[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]`, `EngineTests` `[DoNotParallelize]`): the pump with
  the fake engine (`FakeSpeechEngine`: order, cancel, an error mid-way, leaving early, loading off the caller's thread, a single-threaded
  caller that keeps running while the engine blocks its own thread); the input checks and the factory's refusal before the native library;
  `WhisperLoadLog` on real log lines; the wiring (the runtimes' win-x64 files, x64, nothing of another platform, in the tests' and the
  program's output); no model downloader referenced by the business library (Mono.Cecil) and no network type in the layer's code; the
  normaliser, scoring, corpus and WAV reader; the engine test with `OPMS_SCRIBE_MODEL`.
- `tests\ReleaseFlowTests`: `PackageFilesTests` knows the new packages (components, not-shipped runtimes, counts 37 and 34);
  `ScribeRuntimesReleaseTests` checks the skipped folder, that the release channel does not carry it yet, and the program's wiring.

## Build and test record

Filled in at the gate (below).
