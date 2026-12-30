# WaveNotes

The setup guide is also in [docs/how-to](../../docs/how-to/set-up-the-wavenotes-plug-in.md).

WaveNotes records a visit (or takes an audio file), sends the audio to **Wave** (wave.co) and puts Wave's draft, in SOAP sections, into a
note window, where you check it and save it as a **commlog** or a **procedure note**. Nothing is saved by itself, and notes are saved unsigned.
This guide is for the administrator. WaveNotes is off until its program link has **Enabled** set to 1 and an **API Key** stored.

The program has its own built-in visit recording, transcribed on a computer of the practice ([Record a visit](../../docs/how-to/record-a-visit.md)); WaveNotes
is a separate, optional plug-in that uses Wave's service instead.

## 1. Before you start

- Open PMS - Dental on .NET 10 (64-bit, Windows 10 or 11), and this repository at the same version to build the plug-in.
- A Wave account with API access, and **a signed Business Associate Agreement (BAA) with Wave** before any real patient is recorded. Wave's free
  plan does not list one; ask Wave in writing whether your plan's BAA covers the API.
- Permissions: **Setup** to add the program link; **Manage High Security Program Properties** to enter the API key.
- A microphone on each computer that records visits.

## 2. Build the plug-in (or get its DLL)

The plug-in is not part of the program's setup. Build it from this repository on a computer that builds the program
([building the program](../../docs/develop/building.md)), from a PowerShell that ran `tools\Initialize-BuildEnvironment.ps1`:

```powershell
dotnet build NotePlugins\WaveNotes\WaveNotes.csproj -c Release -p:Platform=x64
```

The result is `NotePlugins\WaveNotes\bin\Release\WaveNotes.dll` (64-bit, .NET 10). Only that one file is installed; leave the other files of the
output folder behind (they are copies of libraries the program already has). Build the plug-in from the same source version as the program
the office runs, and build it again after each update of the program.

## 3. Install the DLL on each computer

1. Close Open PMS - Dental on the computer.
2. Copy `WaveNotes.dll` into the program folder, the folder of `OpenPmsDental.exe` (by default `C:\Program Files\Open PMS - Dental`). Copying
   there needs a Windows administrator.
3. Keep the file name exactly `WaveNotes.dll`: the program loads a plug-in by creating the class `[file name].Plugin`, here `WaveNotes.Plugin`. A
   renamed file is refused.

Every computer that should show the plug-in needs the file. A computer without it ignores the program link.

## 4. Add the program link (once, for the office)

The program link is a row in the database, so it is made once and every computer sees it. In **Setup** > **Program Links** (needs the
**Setup** permission), press **Add** and fill in:

| Field | Value |
|---|---|
| Internal Name | `WaveNotes` |
| Description | `WaveNotes - record a visit with Wave` (what staff see on the button's tooltip and in the list) |
| Enabled | Checked. A plug-in loads only from an enabled link |
| Path of file to open | Blank |
| Optional command line arguments | Blank |
| Plug-in dll name | `WaveNotes.dll` (the file name only; a path below the program folder also works) |
| Add a button to these toolbars | **Chart Module** (recommended). Any module works; the button needs a selected patient |
| Text on button | `Record visit` |
| Button Image | Optional (22x22) |
| Local path override | Blank |

Press **Save**, then close and open Open PMS - Dental on each computer: plug-ins are loaded when the program starts. On that first start the
plug-in adds its settings (below) to the link, with their defaults.

## 5. Get a Wave API key

In your Wave account, create an API key with these scopes: **sessions:import** (send a recording), **sessions:read** (wait for the summary)
and **transcripts:read** (the transcript). WaveNotes needs nothing else. Keep the key somewhere safe until you enter it.

## 6. Enter the settings

In **Setup** > **Program Links**, double-click **WaveNotes - record a visit with Wave** and double-click each property to change it:

| Property | Meaning | Values | Default |
|---|---|---|---|
| Enabled | WaveNotes works for the office | `1` on, `0` off | `0` |
| API Key | The Wave API key. A high-security property: changing it needs **Manage High Security Program Properties**, and the grid shows only asterisks | The key from step 5 | blank |
| Max recording minutes | A recording stops by itself after this long | 1 to 240 | `120` |
| Keep recordings after the draft | `0` deletes each recording once Wave's draft arrives; `1` moves it to the `kept` folder inside the recordings folder, where the office must protect and delete it | `0` or `1` | `0` |
| Recordings folder | Where a recording waits until the draft arrives. Blank means `%LOCALAPPDATA%\OpenPMS-Dental\WaveNotes\recordings` of the Windows user; a full path otherwise (a relative path is ignored) | blank or a full folder path | blank |
| SOAP formatting instructions | The instructions Wave gets with each recording, for the summary's sections | text; blank means the default | a dental SOAP instruction |

**The API Key.** Enter it in the property window and press **Save**. The first time WaveNotes uses it, it stores it encrypted (`osd1$`), as the
program stores other integration keys. That hides the key from someone reading the database, but **does not protect it**: anyone with access to
the database and the program can read it. Protect the database and its backups, and use a key you can revoke in Wave. To change the key, enter
the new one; to stop WaveNotes, set **Enabled** to `0` or clear the key.

Set **Enabled** to `1` last.

### Add or change the API key later

The key can be added, replaced or removed at any time after the plug-in is installed, on any computer of the office, without reinstalling
anything. You need the **Setup** permission to open Program Links and **Manage High Security Program Properties** to change the key; without
the second, the key's property window refuses the change.

**Add a key, or replace the current one**

1. In Wave, create the new key with the scopes **sessions:import**, **sessions:read** and **transcripts:read** (step 5). If you are replacing a
   key, keep the old one working until step 5 below.
2. In Open PMS - Dental: **Setup** > **Program Links**, double-click **WaveNotes - record a visit with Wave**.
3. In the link's properties, double-click **API Key**. The box is empty or shows asterisks: the stored key is never shown back.
4. Paste the new key (no spaces before or after it) and press **Save**, then **Save** in the program link window. The key is stored for the
   whole office; it is not entered per computer.
5. Open WaveNotes once (**Record visit** for any patient, then close the window without recording). This first use stores the key encrypted
   (`osd1$`); until then the key you typed is in the database as plain text, so do it straight away. Then revoke the old key in Wave.
6. Check **Enabled** is `1` if WaveNotes should be on.

When it takes effect: WaveNotes reads its settings each time someone opens **Record visit**, so the new key is used from the next window
opened. A window already open keeps the key it opened with until it is closed; a recording waiting to be sent (**Try again**) is sent with
the key in use when its window was opened. On other computers the program refreshes its program links on its own after a change; if one still
uses the old key, restart the program there.

There is no **Test** button: a wrong or revoked key shows "Wave did not accept the API key", and a key without a scope shows "The Wave API key
lacks a permission", when a recording or audio file is sent. To check a new key without recording a visit, send a short audio file with
**Use audio file...** for a test patient (it uses Wave minutes).

**Remove the key or turn WaveNotes off**

- To pause WaveNotes and keep the key: set **Enabled** to `0`.
- To remove the key: double-click **API Key**, clear the box and press **Save**. WaveNotes then says "No Wave API key is stored" and stays
  off. Revoke the key in Wave as well.
- Deleting the whole program link (Uninstall, below) also deletes the stored key.

**A key that stopped working after the database came from Open Dental**: a key encrypted by Open Dental cannot be read here; the
property shows that it must be entered again. Enter it as above.

## 7. How staff use it

1. Select the patient and press **Record visit** in the toolbar (or right-click in the Chart's progress notes, **Record visit (Wave)...**, which shows
   only while WaveNotes is set up). If a procedure row is selected in the progress notes, it is chosen for the note.
2. Press **Record visit**, confirm that everyone in the room agreed to be recorded, and go on with the visit. The window can stay open while you
   use the program. **Use audio file...** sends a recording made elsewhere instead.
3. Press **Stop and write note**. The audio goes to Wave; after a minute or two Wave's draft appears in the text box. **What was said...** shows
   the transcript.
4. Check and correct every line. Choose **Save as Commlog** (with its type) or **Save as Procedure Note** (with the procedure; a locked procedure
   gets the text appended), then **Save**. The note is saved **unsigned**: the provider signs it in the program if needed.

If Wave cannot be reached, **Try again** sends the same recording again without a second charge. A recording cut off by a log-off or a crash
is offered again the next time the same user opens WaveNotes for the same patient.

## 8. Privacy

- **What leaves the computer:** the audio, the generic title "Dental visit", the time it was recorded and the formatting instructions. The
  patient's name, number and date of birth are not sent, unless someone says them. The key is sent only to Wave.
- **Wave keeps** the audio, transcript and summary until they are deleted in Wave.
- **Recordings on the computer** are not encrypted. They are deleted when the draft arrives (unless **Keep recordings after the draft** is 1),
  when the window is closed without a note, and, for any left over, after a day.
- Use WaveNotes with real patients only after the BAA with Wave is signed, and only with everyone's consent.

## Office-wide and per computer

- **Office-wide** (the database): the program link, its settings (Enabled, the API key and the others) and the toolbar buttons. Change them once, on any computer.
- **Per computer**: the DLL in the program folder, a working microphone, and the recordings folder (per Windows user).

## Update

After an update of the program, build the plug-in from the same version (step 2) and copy the new `WaveNotes.dll` over the old one on each
computer, with the program closed. The program link and its settings stay as they are.

## Uninstall

1. In **Setup** > **Program Links**, open the link and uncheck **Enabled** (or **Delete** it, which also deletes its settings and the stored API key).
2. Delete `WaveNotes.dll` from the program folder on each computer.
3. Optionally delete `%LOCALAPPDATA%\WaveNotes` on each computer (the plug-in's error log and, with the default folder, `OpenPMS-Dental\WaveNotes` holds the recordings folder).

## Troubleshooting

| What you see | What to do |
|---|---|
| No button | The link is not enabled, the computer has no `WaveNotes.dll`, or **Add a button to these toolbars** has no module selected. Restart the program after any change |
| "Error loading Plugin" at startup, "built for .NET Framework" | The DLL is an old build for Open Dental (.NET Framework 4.8). Build it from this repository (step 2) |
| "Error loading Plugin", "32-bit only" or "not a program library" | A wrong or damaged file. Copy the DLL built in step 2 again |
| "The WaveNotes plug-in hit an error and skipped an action" | Details are in `%LOCALAPPDATA%\WaveNotes\errors.log` on that computer. Why a plug-in was not loaded is in the program's log folder, `%ProgramData%\OpenPMS-Dental\Logger\Plugins` (or `%LOCALAPPDATA%\OpenPMS-Dental\Logger\Plugins`) |
| "No Wave API key is stored" or "Enabled set to 0" | Step 6: enter the API Key (needs Manage High Security Program Properties) and set Enabled to 1 |
| "Wave did not accept the API key" | The key is wrong or revoked: create a new one in Wave and enter it again |
| "The Wave API key lacks a permission" | The key needs the scopes sessions:import, sessions:read and transcripts:read |
| "Windows does not find a microphone", or "No sound yet" | Plug in a microphone and check it in Windows' sound settings, and that Windows allows desktop apps to use it |
| "The Wave plan's minutes for this month are used up" or the upload limit | Wait, or change the Wave plan |
| The API key shows "Re-enter" or stops working after a database was moved from Open Dental | Enter the key again |

## For developers

- `NotePlugins/WaveNotes/`: the plug-in (`Plugin.cs` is the entry type `WaveNotes.Plugin`). `NotePlugins/Shared/` holds the note window, the saving
  rules (`NoteWriter`: the same permissions, audit entries and procedure-note history as the program's own windows) and the program-link
  helpers; both plug-ins compile those files into their own DLL, so neither needs the other.
- Hooks used: `ContrChart.InitializeOnStartup_end`, `ContrChart.gridProg_MouseUp_end` (a `ContextMenuStrip`), and
  `PluginBase.LaunchToolbarButton`.
- Settings are programproperty rows (ClinicNum 0) of the link whose Plug-in dll name is `WaveNotes.dll`, added when missing with
  `VendorCredentials` when the loader sets `Host`.
