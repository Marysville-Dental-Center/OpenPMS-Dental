# WisprNotes

The setup guide is also in [docs/how-to](../../docs/how-to/set-up-the-wisprnotes-plug-in.md).

WisprNotes opens a large note window for the selected patient that **Wispr Flow** (a dictation app each user installs) types into, and saves
the text as a **commlog** or a **procedure note**. It also adds **Dictate into note** to the note box of the Procedure window. WisprNotes itself
sends nothing anywhere; Wispr Flow processes the speech with its own service. Notes are saved unsigned. This guide is for the administrator.

The program has its own built-in dictation, transcribed on a computer of the practice ([Set up dictation](../../docs/how-to/set-up-dictation.md)); WisprNotes
is a separate, optional plug-in for offices that use Wispr Flow instead.

## 1. Before you start

- Open PMS - Dental on .NET 10 (64-bit, Windows 10 or 11), and this repository at the same version to build the plug-in.
- **Wispr Flow downloaded and installed** (a separate app, step 5) on each computer where staff dictate, and **a signed Business Associate Agreement (BAA) with Wispr** before dictating about real
  patients (Wispr offers one on its Growth and Enterprise plans; check that it covers your use).
- Permissions: **Setup** to add the program link and change its settings.

## 2. Build the plug-in (or get its DLL)

The plug-in is not part of the program's setup. Build it from this repository on a computer that builds the program
([building the program](../../docs/develop/building.md)), from a PowerShell that ran `tools\Initialize-BuildEnvironment.ps1`:

```powershell
dotnet build NotePlugins\WisprNotes\WisprNotes.csproj -c Release -p:Platform=x64
```

The result is `NotePlugins\WisprNotes\bin\Release\WisprNotes.dll` (64-bit, .NET 10). Only that one file is installed; leave the other files of the
output folder behind (they are copies of libraries the program already has). Build the plug-in from the same source version as the program
the office runs, and build it again after each update of the program.

## 3. Install the DLL on each computer

1. Close Open PMS - Dental on the computer.
2. Copy `WisprNotes.dll` into the program folder, the folder of `OpenPmsDental.exe` (by default `C:\Program Files\Open PMS - Dental`). Copying
   there needs a Windows administrator.
3. Keep the file name exactly `WisprNotes.dll`: the program loads a plug-in by creating the class `[file name].Plugin`, here `WisprNotes.Plugin`. A
   renamed file is refused.

Every computer that should show the plug-in needs the file. A computer without it ignores the program link.

## 4. Add the program link (once, for the office)

The program link is a row in the database, so it is made once and every computer sees it. In **Setup** > **Program Links** (needs the
**Setup** permission), press **Add** and fill in:

| Field | Value |
|---|---|
| Internal Name | `WisprNotes` |
| Description | `WisprNotes - dictate a note with Wispr Flow` (what staff see on the button's tooltip and in the list) |
| Enabled | Checked. A plug-in loads only from an enabled link |
| Path of file to open | Blank |
| Optional command line arguments | Blank |
| Plug-in dll name | `WisprNotes.dll` (the file name only; a path below the program folder also works) |
| Add a button to these toolbars | **Chart Module** (recommended). Any module works; the button needs a selected patient |
| Text on button | `Dictate note` |
| Button Image | Optional (22x22) |
| Local path override | Blank |

Press **Save**, then close and open Open PMS - Dental on each computer: plug-ins are loaded when the program starts. On that first start the
plug-in adds its settings (below) to the link, with their defaults.

## 5. Download, install and set up Wispr Flow (each user, each computer)

**Wispr Flow is required and is not part of the plug-in or of Open PMS - Dental.** WisprNotes only opens the note window; the speech is turned
into text by Wispr Flow, a separate app each user must download, install and sign in to. Without it, WisprNotes still works as a plain typing
window.

1. **Download** Wispr Flow for Windows from its maker's site, <https://wisprflow.ai/downloads> (Windows 10 or 11, 64-bit; check Wispr's
   system requirements, <https://docs.wisprflow.ai/articles/1036674442-supported-devices-and-system-requirements>). If the site's download
   button keeps redirecting, Wispr's help gives the direct installer link <https://dl.wisprflow.ai/windows/latest>. The installer is named
   `WisprFlowInstaller.exe` or `Wispr Flow Setup-v<version>.exe`.
2. **Install** it: the standard install is for the current Windows user, needs no administrator, and goes to `%LOCALAPPDATA%\WisprFlow`. Each
   Windows user who dictates installs it under their own account.
3. **Sign in** with the practice's Wispr account (the plan that has the BAA).
4. In Wispr Flow's settings, **turn off "Improve the model for everyone"**, so dictation is not used to train Wispr's models, and turn on its
   HIPAA settings if your plan has them.
5. **The hotkey.** Wispr Flow's default dictation shortcut on Windows is **Ctrl + Win**: hold both keys while speaking and let go to finish
   (push-to-talk). **Ctrl + Win + Space** starts hands-free dictation, which keeps listening until you press the shortcut again.
6. **To see or change the hotkey:** open Wispr Flow (its icon in the Windows taskbar's notification area, or the Start menu) and go to
   **Settings** > **General** > **Shortcuts**, then **Change**; in some versions it is **Settings** > **Defaults** > **Change shortcut** (click the
   pencil icon), or **Help** > **Change shortcuts**. Press the new keys (up to three on Windows). Choose keys that Open PMS - Dental and the
   office's other programs do not use; another dictation app or a keyboard maker's utility can take over the shortcut. **Reset to default**
   puts back Ctrl + Win without asking. Wispr's guide: <https://docs.wisprflow.ai/articles/2612050838-supported-unsupported-keyboard-hotkey-shortcuts>.
7. Tell staff the hotkey each computer uses; the WisprNotes window does not know or change it.

## 6. Settings

In **Setup** > **Program Links**, double-click **WisprNotes - dictate a note with Wispr Flow** and double-click a property to change it:

| Property | Meaning | Values | Default |
|---|---|---|---|
| Default commlog type | The commlog type chosen when the window opens | The name of a type in **Setup** > **Definitions** > **Commlog Types**; blank or an unknown name means Misc | blank |
| Expand Quick Paste by default | Whether **Expand ?abbreviations (Quick Paste)** starts checked, so `?abbr` is replaced by its Quick Paste note on saving | `1` or `0` | `1` |

## 7. How staff use it

1. Select the patient and press **Dictate note** in the toolbar, or right-click in the Chart's progress notes, **Dictate note (Wispr Flow)...**. If a
   procedure row is selected, it is chosen for the note.
2. Click in the large box, **hold the Wispr Flow hotkey (by default **Ctrl + Win**) and speak**; Wispr Flow types the words. Edit as needed. Saying "Subjective: ...
   Objective: ... Assessment: ... Plan: ..." and pressing **Format as SOAP** puts each part under its heading.
3. Choose **Save as Commlog** (with its type) or **Save as Procedure Note** (with the procedure; a locked procedure gets the text appended),
   then **Save**. The note is saved **unsigned**.
4. In a Procedure window, right-click in the note box, **Dictate into note (Wispr Flow)...**: the text goes into the note where the cursor is,
   and the Procedure window saves it (and asks for a signature) as usual.

## Office-wide and per computer

- **Office-wide** (the database): the program link, its settings and the toolbar buttons. Change them once, on any computer.
- **Per computer**: the DLL in the program folder and Wispr Flow with its settings (per Windows user).

## Update

After an update of the program, build the plug-in from the same version (step 2) and copy the new `WisprNotes.dll` over the old one on each
computer, with the program closed. The program link and its settings stay as they are.

## Uninstall

1. In **Setup** > **Program Links**, open the link and uncheck **Enabled** (or **Delete** it, which also deletes its settings).
2. Delete `WisprNotes.dll` from the program folder on each computer.
3. Optionally delete `%LOCALAPPDATA%\WisprNotes` on each computer (the plug-in's error log).

## Troubleshooting

| What you see | What to do |
|---|---|
| No button | The link is not enabled, the computer has no `WisprNotes.dll`, or **Add a button to these toolbars** has no module selected. Restart the program after any change |
| "Error loading Plugin" at startup, "built for .NET Framework" | The DLL is an old build for Open Dental (.NET Framework 4.8). Build it from this repository (step 2) |
| "Error loading Plugin", "32-bit only" or "not a program library" | A wrong or damaged file. Copy the DLL built in step 2 again |
| "The WisprNotes plug-in hit an error and skipped an action" | Details are in `%LOCALAPPDATA%\WisprNotes\errors.log` on that computer. Why a plug-in was not loaded is in the program's log folder, `%ProgramData%\OpenPMS-Dental\Logger\Plugins` (or `%LOCALAPPDATA%\OpenPMS-Dental\Logger\Plugins`) |
| Nothing is typed when speaking | Wispr Flow is not running, not signed in, or its hotkey is different (default Ctrl + Win; step 5 shows where to see and change it): check Wispr Flow. Click in the big box first |
| `?abbr` is not replaced | Check **Expand ?abbreviations** in the window, and that the abbreviation exists for the note's Quick Paste category |
| The default commlog type is not chosen | The name in **Default commlog type** must match a commlog type's name exactly (case is ignored) |

## For developers

- `NotePlugins/WisprNotes/`: the plug-in (`Plugin.cs` is the entry type `WisprNotes.Plugin`). `NotePlugins/Shared/` holds the note window, the saving
  rules (`NoteWriter`: the same permissions, audit entries and procedure-note history as the program's own windows) and the program-link
  helpers; both plug-ins compile those files into their own DLL, so neither needs the other.
- Hooks used: `ContrChart.InitializeOnStartup_end`, `ContrChart.gridProg_MouseUp_end` (a `ContextMenuStrip`), `FormProcEdit.FillControlsOnStartup_end`, and
  `PluginBase.LaunchToolbarButton`.
- Settings are programproperty rows (ClinicNum 0) of the link whose Plug-in dll name is `WisprNotes.dll`, added when missing with
  `VendorCredentials` when the loader sets `Host`.
