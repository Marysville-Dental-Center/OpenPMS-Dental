# The dictation model benchmark (SCRIBE-0), 2026-11-29

The measurements that choose the default dictation model ([scribing.md](../specs/scribing.md), sections 3 and 8.1;
[port note SCRIBE-0](../port-notes/SCRIBE-0.md)). Taken with `tools\ScribeBench` through the program's own speech layer
(`OpenPmsDentalBusiness\Speech`), Whisper.net 1.9.1 and whisper.cpp v1.8.5.

The tool and the layer were this repository's until 2026-12-21; the tool is now in the repository `scribe-speech-to-text`.

## The test computer and the conditions

- **The project's build PC**, described by its parts only: Intel Core i7-10700T (8 cores, 16 threads, 2.0 GHz base, a 35 W part), 32 GB
  RAM, NVIDIA RTX A1000 with 8 GB (driver 596.71) and the processor's Intel UHD Graphics 630; Windows 11 Pro (build 26300).
- **Vulkan devices whisper.cpp found:** device 0, NVIDIA RTX A1000 (fp16, cooperative matrices `NV_coopmat2`); device 1, Intel UHD Graphics
  630. The layer used device 0 (its default) for every GPU run.
- **A shared, busy machine:** five other agents built and tested on it at the same time, and this package's own build and Core gate ran during
  the GPU runs. Every run was a child process at below-normal priority, one at a time; the whole computer's CPU load in the second before each run
  was 10 to 86% (recorded per run). GPU timings depend little on that; CPU timings depend on it a lot, so the CPU numbers are an upper bound.
  The decisive GPU configurations ran three times each: the spread was under 0.03 in real-time factor and nil in accuracy.
- **The corpus:** 60 synthetic dental dictation sentences (tooth numbers, surfaces, quadrants, millimetre values, probing depths, mobility and
  furcation grades, MOD, DO, MO, MODB, OB, PFM, RCT, SRP, BWX, FMX, PA, CEJ; no CDT code or descriptor text), each spoken by the three
  English voices of Windows speech synthesis (Microsoft David, Mark and Zira; the desktop form of a voice that has both is left out): 180 clips
  of 2.5 to 5.4 seconds, 687 seconds in all, 16 kHz 16-bit mono. 1,305 reference words, 462 of them dental terms. One warm-up clip per process,
  not counted.
- **The same settings for every model:** language `en`, 8 threads, whisper.cpp's default decoding (greedy with its temperature fallback, no
  flash attention), one clip per transcription as dictation will send it. "Dental" runs give the benchmark's prompt (`Corpus.DentalPrompt`:
  the kinds of words a dental note uses, written for the purpose, no CDT text); it shares words with the sentences, so it shows the prompt's
  effect at its best.
- **Scoring:** reference and transcript normalised alike (case, punctuation, number words to digits, spelt letters joined, "millimetres" to
  "mm"); word-error rate (WER) over all words; dental-term error rate over the tagged reference words not matched exactly in the word-level
  alignment; 95% bootstrap intervals over the clips (2,000 resamples, fixed seed).
- **Speed:** load time; real-time factor (RTF), the transcription time of all clips over their audio length, load excluded (under 1 keeps up
  with speech); latency, the time from handing over a clip to its last segment (median and slowest). whisper.cpp pads every clip to 30 seconds,
  so a short clip costs a full pass and the RTF of 3 to 5 second clips is higher than that of long audio.
- **Memory:** the child's peak working set; on the GPU, the buffers whisper.cpp reports it allocated on the device (the model and one
  transcription's state). `nvidia-smi` lists no Vulkan process under Windows' display driver model, so it gave nothing.
- **CPU runs:** 12 clips each (every 15th, spread over the voices and sentences), with the prompt, because each clip takes 6 to 80 seconds on
  this CPU; their accuracy has wide intervals and only confirms the GPU's.

## Results on the GPU (Vulkan, NVIDIA RTX A1000), all 180 clips

| Model | File | Prompt | Runs | Load s | RTF | Latency median / slowest s | GPU buffers | Peak RAM | WER (95% interval) | Dental-term errors (95% interval) |
|---|---|---|---|---|---|---|---|---|---|---|
| large-v3-turbo | 1549 MB | none | 1 | 3.44 | 0.26 | 0.76 / 11.45 | 2071 MB | 430 MB | 10.8% (8.5% to 13.2%) | 18.2% (13.4% to 23.1%) |
| large-v3-turbo | 1549 MB | dental | 1 | 2.72 | 0.26 | 0.81 / 4.94 | 2071 MB | 398 MB | 8.7% (6.7% to 10.7%) | 10.8% (7.2% to 15.0%) |
| large-v3-turbo q8_0 | 834 MB | none | 1 | 1.67 | 0.27 | 0.82 / 11.63 | 1321 MB | 423 MB | 10.9% (8.6% to 13.3%) | 18.6% (14.2% to 23.4%) |
| large-v3-turbo q8_0 | 834 MB | dental | 1 | 1.66 | 0.23 | 0.83 / 3.79 | 1321 MB | 372 MB | 8.7% (6.7% to 10.7%) | 10.8% (7.2% to 15.0%) |
| large-v3-turbo q5_0 | 547 MB | none | 1 | 11.99 | 0.23 | 0.86 / 2.23 | 1021 MB | 487 MB | 10.4% (8.0% to 12.9%) | 18.2% (13.3% to 23.3%) |
| large-v3-turbo q5_0 | 547 MB | dental | 1 | 1.28 | 0.28 | 0.88 / 12.64 | 1021 MB | 423 MB | 9.3% (7.3% to 11.4%) | 11.7% (7.9% to 15.9%) |
| large-v3 | 2952 MB | none | 1 | 5.27 | 0.32 | 1.07 / 6.73 | 3835 MB | 376 MB | 13.3% (10.6% to 16.1%) | 22.3% (17.3% to 27.5%) |
| large-v3 | 2952 MB | dental | 3 | 4.87 | 0.29 (0.28 to 0.31) | 1.10 / 1.30 | 3835 MB | 377 MB | 6.5% (4.7% to 8.4%) | 8.0% (5.2% to 11.1%) |
| large-v3 q5_0 | 1031 MB | none | 1 | 1.94 | 0.31 | 1.09 / 11.71 | 1822 MB | 290 MB | 13.7% (11.1% to 16.6%) | 23.2% (18.4% to 28.4%) |
| large-v3 q5_0 | 1031 MB | dental | 3 | 1.97 | 0.30 (0.29 to 0.37) | 1.13 / 1.41 | 1822 MB | 289 MB | 6.4% (4.6% to 8.3%) | 8.0% (5.2% to 11.1%) |
| medium | 1463 MB | none | 1 | 3.56 | 0.24 | 0.76 / 16.15 | 2078 MB | 446 MB | 12.2% (9.9% to 14.7%) | 19.7% (15.0% to 24.6%) |
| medium | 1463 MB | dental | 1 | 2.60 | 0.24 | 0.81 / 6.34 | 2078 MB | 418 MB | 8.2% (6.4% to 10.1%) | 11.9% (8.3% to 15.7%) |
| small | 465 MB | none | 1 | 1.05 | 0.12 | 0.46 / 0.58 | 846 MB | 351 MB | 19.8% (17.0% to 22.6%) | 31.6% (26.4% to 36.9%) |
| small | 465 MB | dental | 1 | 0.97 | 0.13 | 0.48 / 1.29 | 846 MB | 338 MB | 13.3% (10.9% to 15.8%) | 15.2% (10.9% to 19.7%) |
| small q5_1 | 181 MB | none | 1 | 0.63 | 0.07 | 0.25 / 2.25 | 549 MB | 311 MB | 20.2% (17.4% to 23.0%) | 32.0% (26.8% to 37.2%) |
| small q5_1 | 181 MB | dental | 1 | 0.68 | 0.08 | 0.28 / 0.42 | 549 MB | 311 MB | 13.9% (11.5% to 16.4%) | 16.7% (12.5% to 21.1%) |

"GPU buffers" is what whisper.cpp reports it allocated on the GPU. Peak RAM is the process's own. The three runs of the decisive
configurations gave the same text each time; the RTF column shows their median and range.

## Results on the CPU (12 clips, with the prompt)

| Model | Build | Load s | RTF | Latency median / slowest s | Peak RAM | WER (95% interval) | Dental-term errors (95% interval) |
|---|---|---|---|---|---|---|---|
| large-v3-turbo | CPU build | 2.08 | 7.38 | 27.54 / 35.77 | 2049 MB | 21.4% (9.9% to 31.2%) | 51.9% (26.3% to 68.0%) |
| large-v3-turbo q8_0 | CPU build | 1.03 | 7.33 | 25.37 / 47.02 | 1334 MB | 21.4% (9.9% to 31.2%) | 51.9% (26.3% to 68.0%) |
| large-v3-turbo q5_0 | CPU build | 0.74 | 8.09 | 29.08 / 43.64 | 1048 MB | 21.4% (9.9% to 31.2%) | 51.9% (26.3% to 68.0%) |
| large-v3 | CPU build | 3.89 | 10.68 | 36.70 / 78.19 | 3733 MB | 4.8% (0.0% to 12.3%) | 11.1% (0.0% to 31.8%) |
| large-v3 q5_0 | CPU build | 1.36 | 10.63 | 37.81 / 70.00 | 1813 MB | 4.8% (0.0% to 12.3%) | 11.1% (0.0% to 31.8%) |
| large-v3 q5_0 | Vulkan build, GPU off | 1.17 | 8.93 | 35.08 / 38.88 | 1813 MB | 4.8% (0.0% to 12.3%) | 11.1% (0.0% to 31.8%) |
| medium | CPU build | 2.00 | 5.38 | 20.61 / 30.66 | 2047 MB | 15.5% (7.5% to 22.2%) | 33.3% (0.0% to 47.4%) |
| small | CPU build | 0.63 | 1.65 | 6.16 / 7.58 | 861 MB | 26.2% (15.0% to 35.1%) | 48.1% (27.8% to 61.1%) |
| small q5_1 | CPU build | 0.34 | 1.81 | 7.08 / 7.96 | 578 MB | 26.2% (15.0% to 35.1%) | 48.1% (27.8% to 61.1%) |

The CPU numbers come from 12 clips on a CPU that other builds were using at the same time (10 to 52% load before these runs); they are
upper bounds, and their accuracy intervals are wide.

## The model files

From whisper.cpp's model repository on Hugging Face (`ggerganov/whisper.cpp`), downloaded into a folder outside the repository; each
SHA-256 computed here is the one Hugging Face lists.

| Model | File | Bytes | SHA-256 |
|---|---|---|---|
| large-v3-turbo | `ggml-large-v3-turbo.bin` | 1624555275 | `1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69` |
| large-v3-turbo q8_0 | `ggml-large-v3-turbo-q8_0.bin` | 874188075 | `317eb69c11673c9de1e1f0d459b253999804ec71ac4c23c17ecf5fbe24e259a1` |
| large-v3-turbo q5_0 | `ggml-large-v3-turbo-q5_0.bin` | 574041195 | `394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2` |
| large-v3 | `ggml-large-v3.bin` | 3095033483 | `64d182b440b98d5203c4f9bd541544d84c605196c4f7b845dfa11fb23594d1e2` |
| large-v3 q5_0 | `ggml-large-v3-q5_0.bin` | 1081140203 | `d75795ecff3f83b5faa89d1900604ad8c780abd5739fae406de19f23ecd98ad1` |
| medium | `ggml-medium.bin` | 1533763059 | `6c14d5adee5f86394037b4e4e8b59f1673b6cee10e3cf0b11bbdbee79c156208` |
| small | `ggml-small.bin` | 487601967 | `1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b` |
| small q5_1 | `ggml-small-q5_1.bin` | 190085487 | `ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb` |

## Findings

1. **Every model keeps up with speech on the GPU.** The real-time factor is 0.07 to 0.32, so a short clip's text is there 0.3 to 1.1
   seconds (median) after it is handed over. Most runs have a few slow clips (up to 16 seconds) where whisper.cpp falls back to a higher
   temperature and decodes again; with the prompt, large-v3's and large-v3 q5_0's slowest clip took 1.3 to 1.4 seconds in all three runs.
2. **The prompt matters more than the model.** It halves the large models' word errors (large-v3: 13.3% to 6.5%) and cuts their dental-term
   errors by two thirds (22.3% to 8.0%). Without a prompt large-v3 is no better than turbo or medium; with one it is the most accurate.
3. **Quantisation costs nothing measurable.** large-v3 q5_0 gives the same words as large-v3 (6.4% and 6.5%, dental 8.0% both, in all three
   runs), turbo q8_0 the same as turbo; turbo q5_0 is a little worse (9.3%), inside the interval. The quantised files load faster and need half
   the GPU memory or less.
4. **large-v3 against turbo, with the prompt:** 6.4% against 8.7% of words and 8.0% against 10.8% of dental terms; the intervals overlap a
   little. turbo answers about 0.3 seconds sooner per clip (0.8 against 1.1 seconds).
5. **Nothing keeps up on the CPU of this computer.** small comes closest (RTF 1.65, about 6 seconds for a 4-second clip); large-v3 q5_0 takes
   about 35 to 38 seconds per clip (RTF about 9 to 11). The Vulkan build with the GPU off, the fallback of a computer whose Vulkan driver finds
   no usable GPU, runs as the CPU build does (RTF 8.9 against 10.6, within the noise of the busy machine) and gives the same text.
6. **The errors left (for SCRIBE-2's prompt and normalising):** "tooth" heard as "two" ("Tooth 3" written "2 3"), probing depths run together
   ("4 4 5" written "445"), a spelt abbreviation merged with "a" ("a PA" written "APA", "a DO" written "ado"), "MO" written "ammo", "buccal"
   written "buckle". The turbo models on the CPU's 12 clips (51.9% dental-term errors, the same text for all three files) fail on exactly these.
7. **GPU memory:** large-v3 3.8 GB, large-v3 q5_0 1.8 GB, turbo and medium 2.1 GB, turbo q8_0 1.3 GB, turbo q5_0 1.0 GB, small 0.5 to 0.85 GB.
8. **Synthetic speech is cleaner than a person's:** one speaker per clip, no accent, no room noise, no mask. The numbers rank the models; a
   person's dictation will have more errors, and SCRIBE-2 measures with the office's own prompt and the normalising against this baseline.

## Recommendation

**The default: large-v3 q5_0** (`ggml-large-v3-q5_0.bin`, 1,081,140,203 bytes, SHA-256
`d75795ecff3f83b5faa89d1900604ad8c780abd5739fae406de19f23ecd98ad1`). It is the most accurate model measured (tied with full-precision
large-v3, which needs three times the disk and twice the GPU memory), it keeps up with speech on the GPU (RTF 0.30, the text about 1.1 seconds
after a short clip, the slowest clip 1.4 seconds), and it needs 1.8 GB of GPU memory, so a GPU with 4 GB holds it. The setup package grows by
1.03 GB.

- **The next candidate, large-v3-turbo q8_0** (874 MB, 1.3 GB of GPU memory), answers about 0.3 seconds sooner and makes about one more word
  error in 40. It is the choice if the owner prefers a smaller setup or GPUs with less than 2 GB free.
- **The CPU fallback:** on a computer without a usable GPU the same model runs on the CPU (the CPU build, or the Vulkan build with the GPU off)
  with the same text but far too slowly for live dictation here: about 35 to 40 seconds for a 4-second clip. SCRIBE-1 says so when dictation
  starts on the CPU. The only model that comes near real time on this CPU is small (RTF 1.65, about 6 seconds a clip, 13% of words wrong on
  the GPU with the prompt); whether the setup also carries it for computers without a GPU is a question for the owner.
