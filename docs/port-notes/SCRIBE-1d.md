# Port note: SCRIBE-1d, Setup > Dictation

Design: [scribe-1-dictation.md](../specs/scribe-1-dictation.md), section 8, and [scribing.md](../specs/scribing.md), sections 8.3, 8.8 and 10. A
feature of the fork's own (no Open Dental code), over [SCRIBE-1](SCRIBE-1.md) (the logic) and [SCRIBE-1b](SCRIBE-1b.md) (the microphone and
the buttons). How-to: [set-up-dictation.md](../how-to/set-up-dictation.md).

## What was built

| Part | Where |
|---|---|
| This computer's microphone, shortcut key, tones and, since [SCRIBE-5b](SCRIBE-5b.md), voice perio's pause; the user's press or hold; which keys can be the shortcut (`DictationShortcut`) | `OpenPmsDentalBusiness/Api/Speech/DictationComputerSettings.cs` |
| Reading and saving each part of the API, each on its own (`DictationSetupClient`) | `DictationSetupLogic.cs`, the same folder |
| Every text of the window, and the API's refusals in staff words | `DictationSetupTexts.cs` |
| Test: five seconds, read back, the file deleted | `DictationMicrophoneTest.cs` |
| "Press the button", and the devices put back | `DictationButtonLearner.cs` |
| The window and its three small ones: Press the Button, a device, who may review | `WpfControlsOD/Frms/Speech/` (WPF windows are in that project; the hardware comes in through `DictationSetupWindowData`) |
| Opening it with this computer's hardware | `OpenPmsDental/Dictation/DictationSetupL.cs` |
| **Setup > Dictation** in the flat list, after Dental Schools, with an API address ([ui-organization.md](../specs/ui-organization.md) #76) | `FormOpenDentalMenus.cs`, `FormOpenDental.cs` (`RefreshMenuFrontDesk`) |
| `ApiSettingsTab`: read only with a reason, a note line of the window's own, a question before the save, the Alt keys | `WpfControlsOD/Frms/ApiSettingsView.cs` |

## Where it is kept

- **On the computer:** `%LOCALAPPDATA%\OpenPMS-Dental\dictation.xml`, beside the softphone's audio devices and read the same way (16 KB at
  most, no DTD, every value checked; a bad file gives the defaults). A microphone is found by Windows' ID, else by its device key.
- **With the user:** press or hold is a row of the program's own table, `DictationHoldToTalk` and the user's number in `forksetting`
  ([fork-settings-table.md](../specs/fork-settings-table.md)): nothing in Open Dental's tables. Like the size of a window it needs no
  permission and is not in the security log, so it is written with `ForkSettings.UpdateValueIfUnchanged`.
- **For the practice:** the OpenPMS API (the devices, the Speech part of the catalog, the review assistants).

## Choices where the design leaves room

- **Opening needs no permission.** Everyone may choose their computer's microphone and how they dictate. Without Security Admin the other
  two tabs are read only and name the permission.
- **The lists are saved at once,** device by device and user by user; the catalog's settings and This Computer have Save, as elsewhere in the
  program. On a `412` the list is read again and the edit window closes; on a `422` it stays open with what was entered.
- **A microphone is added by choosing it** among those connected ("Say something" in the design): Windows names them, and the name can be changed.
- **The first button learned** of a device is offered as Note; the others have to be chosen.
- **A dictation folder this computer cannot use** can be saved after a question: the computer may be the one that is wrong. A path that is not
  a shared folder is refused, as the API does.
- **The shortcut key** is a letter or digit with Ctrl and Shift, or F13 to F24. F1 to F12 are the Appointments and Chart modules', Ctrl with
  Alt types on many keyboards, and Ctrl+Shift+C, F and W are the main window's.
- **Transcription Computer** is read again every 15 seconds while its tab is open: the service reports once a minute, and
  `speech.transcriber.changed` does not come when only `Problem` changes. These reads do not keep the user's session alive.
- **Connected here** is "Not known" for a button device: Windows says only which key was pressed.
- **A provider hidden since** is shown by name, marked, and stays with the device; it is not offered for another.
- **The level** fills over 60 decibels: a linear bar hardly moves with speech.

## For the program's one button source

`DictationSetupL.ShowSetup(source, setupChanged)` takes the program's `IDictationButtonSource` and an action. While Press the Button is
open, and only then, the source hears every device (`SetDevices(null)`); then it is given the practice's again. The action is called after
a device or this computer's settings were saved, and when the window closes. With no source given, one is made for the window. A press
made for the prompt is raised to every listener of the source, so the listener that starts dictations ignores presses while Setup is open.

## Tests

`OpenPmsApiTests`: `DictationSetupTests` (the settings kept and read, bad files, the shortcut keys, the test and its file, the button learned and the
devices put back, each list's texts, the `412`s and `422`s, a part not served, the API not answering, the folder) and `DictationSetupGallery`
(the layout audit of every state, read only, a button learned twice, the window read from the tests' API with a device saved and one changed
elsewhere). `FORKSETTests`: press or hold on a database. `UiRefreshTests`: the entry, the toolbar rows. No microphone, keyboard or sound is used.

## Gallery

G-SCRIBE-1d, `OPMS_SCRIBE1D_GALLERY`: every tab and small window in its states at 100% and 150%, 74 pictures; those shown to the owner are approved (G-SCRIBE-1 and G-SCRIBE-FINAL). WPF
draws nothing on a disconnected desktop by itself; `WpfGalleryKit.RendersWpf` now sets WPF's own switch for a session without a display
(`ShouldRenderEvenWhenNoDisplayDevicesAreAvailable`), so these galleries can be drawn there too.

The audit before the owner's review fixed: the shortcut's refusal cut to one line; an empty list whose columns collapsed, with a scroll bar;
rows of unused space in This Computer, Transcription Computer and the device windows; the last of a device's eight actions hidden behind a scroll bar; Reload out of line on Practice; a device known only by
its model not marked; a blank "Connected here" that read as not connected.

## Not in this part

The Dictation window, the Dictate buttons, My dictations and `DictationHost` ([SCRIBE-1c](SCRIBE-1c.md)). What only real devices can show is in [SCRIBE-1b](SCRIBE-1b.md).
