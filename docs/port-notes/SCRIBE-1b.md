# Port note: SCRIBE-1b, dictation's microphone and buttons

Design: [scribe-1-dictation.md](../specs/scribe-1-dictation.md), sections 3, 7 and 9, and [scribing.md](../specs/scribing.md), sections 2
and 8.3. A feature of the fork's own (no Open Dental code). This is the hardware layer only: no window and no call to the OpenPMS API, so
nothing a user sees, no how-to guide and no release note (SCRIBE-1's windows bring them).

## What was built

| Part | Where |
|---|---|
| The seams: `IDictationRecorder`, `IDictationMicrophones`, `IDictationButtonSource` and what they give | `OpenPmsDentalBusiness/Api/Speech/DictationHardware.cs` |
| `PcmWavFile`: writes the WAV file as it is recorded, repairs one a crash left open, checks and reads one | `OpenPmsDentalBusiness/Api/Speech/PcmWavFile.cs` |
| `MicrophoneRecorder` (the recorder), `DictationConverter` (to 16 kHz, 16-bit, mono), `WasapiDictationCapture` behind `IDictationCapture` | `OpenPmsDental/Dictation/` |
| `Microphones` (the list), `DictationDeviceKey` (how a device is known again), `DictationDeviceTree` (Windows' device tree, `cfgmgr32`) | the same |
| `RawInputButtons` with `RawInputData` (the bytes and the names) and `RawInputSystem` (`user32`, `hid.dll`) behind `IRawInputSystem` | the same |
| `DictationTones.Play(Started, Ended, NotStarted)` | the same |

No new package: NAudio 3.3.0 (`NAudio.Wasapi`, `NAudio.Core`) was there.

## How a window uses it

- **`MicrophoneRecorder.Start` and `Stop` off the UI thread.** Start waits until the device is open (a Bluetooth microphone can take a
  second or more; 15 seconds at most), Stop until the last piece is written (3 seconds at most, also when a driver hangs). Pause, Resume and
  the properties return at once. Events come on the recording's thread: a handler posts to its window and never waits for it.
- **After `EndedEarly`** the file is closed. `Stop` gives the same result again, `Cancel` then deletes the file. A Stop that comes before
  the event takes its place: one of the two gives the result, never both. `Cancel` after a `Stop` deletes nothing: the file is the caller's.
- **`Dispose` while recording** stops and keeps the file.
- **A crash:** the file's lengths are then not its size. `PcmWavFile.Repair` makes it whole; at most the last fifth of a second is lost. A
  file shorter than a header holds nothing and can be deleted.
- **`Microphones.GetMicrophones` off the UI thread.** It opens no microphone.
- **One `RawInputButtons` for the program,** made and disposed on the UI thread, shared by the main window and Setup: Windows sends the keys
  of a process to one window. A second one hears nothing (`IsListening` is false, and the log says so). Until `SetDevices` is called, and
  with an empty list, nothing is listened to.
- **A tone played while recording is in the recording** when the microphone hears the speaker. The tones last 0.16 to 0.27 seconds.

## The resampler, measured

One minute of sound, NAudio 3.3.0, .NET 10 Release, one thread of a desktop processor. Levels in dB against the tone's own; above 8 kHz,
what is left of the tone is folded back into the speech.

| From 48 kHz | 3 kHz | 6 kHz | 7 kHz | 7.5 kHz | 8.3 kHz | 8.5 kHz | 10 kHz | 12 kHz | CPU for a minute |
|---|---|---|---|---|---|---|---|---|---|
| `WdlResamplingSampleProvider` | -0.6 | -7.7 | -11.7 | -13.9 | -17 | -18 | -25 | -34 | 62 ms |
| `MediaFoundationResampler`, quality 60 | 0.0 | 0.0 | 0.0 | 0.0 | -100 | -108 | -110 | -124 | 100 ms |
| `WdlResampler`, sinc of 64 | 0.0 | -0.1 | -1.7 | -4.1 | -12 | -15 | -56 | -117 | 86 ms |
| `WdlResampler`, sinc of 128 | 0.0 | 0.0 | -0.2 | -2.6 | -20 | -29 | -113 | -123 | 165 ms |
| **`WdlResampler`, sinc of 256** | 0.0 | 0.0 | 0.0 | -0.9 | -52 | -109 | -122 | -159 | 316 ms |
| `WdlResampler`, sinc of 512 | 0.0 | 0.0 | 0.0 | 0.0 | -116 | -114 | -144 | -143 | 658 ms |

From 44.1 kHz the figures are the same within a few dB, except that `WdlResamplingSampleProvider` also adds noise 62 dB below the tone; from
8 kHz it takes 11 dB off a 3 kHz tone, and the others change nothing.

- **Chosen: `WdlResampler` with a sinc of 256** (longer in proportion above 48 kHz), 0.5% of one core. It is managed code fed buffer by
  buffer. The same second of noise given in buffers of 1, 7, 441, 480 or random samples comes out the same (0 at 48 and 8 kHz, 5e-7 of full
  scale at 44.1 kHz): no sample is dropped or repeated. The length is exact to the nearest sample, and a click stays at its place in time.
- **Not `WdlResamplingSampleProvider`,** one of the two the design named: it sets the same class to its weak filter, which dulls the
  consonants and folds what is above 8 kHz into them.
- **Not `MediaFoundationResampler`,** the other: its filter is as good, but it pulls from a source and takes a source that has nothing yet
  for the end of the sound, and it is a COM object to be fed and drained at each pause.

## Decisions

- **The capture loop is the recorder's own,** over NAudio's `AudioClient`. NAudio's `WasapiCapture` (marked obsolete) and `WasapiRecorder`
  leave their loop at Stop without reading what the device still holds, which would cut the end of the last word. Windows keeps two seconds
  for the loop, so a slow disk loses nothing; if Windows says sound was lost, the count is logged.
- **Pause:** the microphone stays open (a Bluetooth microphone would need time to come back) and its sound is thrown away. What it had
  captured before the button counts as said before it. Each stretch between pauses has its exact length; the last and first 5 ms at the
  joint are faded so that it does not click.
- **A microphone that gives nothing for 5 seconds** has gone, also when Windows does not say so: an open microphone gives silence too.
- **A full disk:** `WriteFailed`, and the file is made whole with what did reach the disk. `WriteFailed` without a length means that the recorder does not
  know (a slow disk, or another program holds the file): the file is there, and is asked later ([SCRIBE-1c](SCRIBE-1c.md)).
- **Device keys,** at most 100 characters: `bt:` and the address; `usb:` with vendor, product and serial number, lower case; `name:`, vendor
  and product, and the name (`IsKeyUnique` false). Windows' own made-up ID of a USB device (it has `&` in it, and changes
  with the socket) and the fillers some makers leave (all one digit, `0123456789ABCDEF`) are no serial number. The number Windows puts before the second device of a model
  ("Microphone (2- ...)") differs between computers and is left out of the key. The search upwards ends at the device: a hub's or the
  Bluetooth radio's number is never taken for the device's.
- **A device known only by its model** (no address, no serial number of its own) has the vendor and product number in its key when Windows
  gives them, `name:1111:2222:USB Keyboard`: another maker's keyboard of the same name is then not listened to in its place. Two devices of
  the same model still share a key. A button device with none of all these is not listened to: its key would fit any other.
- **Buttons are not a key logger.** Windows sends the listening window every key of every keyboard. The class reads the header of each
  message (which device), and the key only of a device that was asked for. No key is logged. In Setup, when every device is asked for, only
  the last press is kept, to tell its repeats.
- **Names of buttons:** a key of the number pad is named by its place (`Key.Num7`), because its code changes with Num Lock. Shift, Ctrl, Alt
  and the Windows key are held with other keys and are no buttons themselves: a button that sends Ctrl+C is `Key.C`. A code Windows has no
  key for is named by its scan code (`Key.SCE06F`).
- **Keys made by a program** (`SendInput`) have no device and never count.
- **Raw Input is used nowhere else:** no other code of the program, no library in its output folder (NAudio, WebView2's parts, WPF, Windows
  Forms) calls `RegisterRawInputDevices`. A vendor's library loaded into the program could; then its registration is left alone, the buttons
  are not heard, and the log says why.

## What only real devices can show

No microphone was recorded and no keyboard listened to for this package. The device list, the device tree with a USB keyboard, registering
and ending Raw Input (with a kind of device that was not there) and the texts for a missing microphone were tried on a computer without a
microphone or a sound device. Still to try, with the devices of [scribing.md](../specs/scribing.md), 8.3:

- recording itself (`WasapiDictationCapture`), with a USB and a Bluetooth microphone: the format Windows gives, the time to open, pulling
  the plug, switching off and going out of reach while recording;
- the tones on a real loudspeaker, and whether the microphone hears them;
- the keys: whether a Bluetooth endpoint leads to its address, whether the serial number of a USB microphone is its own (some makers give
  every unit the same one, which cannot be told from a real one), and whether both are the same on a second computer. The receiver of a
  2.4 GHz microphone is the device Windows sees: a receiver left in each room would make one microphone several;
- the buttons: a real press, a media remote's reports (`HidP_GetUsagesEx`), what a remote sends after it has slept, and which keys it can
  be set to.

Known limits: Windows does not pass keys to the program while a program run as administrator is in front, and a remote desktop session does
not say which device a key came from, so the buttons need the program on the computer they are connected to.

## Tests

`tests/DictationTests` (new; `[assembly: Parallelize(Scope=ExecutionScope.ClassLevel)]`, no database, no device, no sound): the WAV file's
bytes, a crash, hostile files with every header byte changed; the converter from 8 to 192 kHz, one to eight channels and all four sample
types; the recorder with a made-up microphone (pause, stop, cancel, lost, hanging, a full disk, a stop while it opens); device keys from
made-up device trees; Raw Input from bytes with made-up devices; the tones' samples.
