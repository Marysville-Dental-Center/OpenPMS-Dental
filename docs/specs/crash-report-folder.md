# CRASH-FOLDER: crash reports in one folder of the practice

Owner, 2026-12-31: the folder of the crash reports is a setting, so that the reports of all computers can be in one place.

**Status:** designed and built on 2026-12-31. Extends the crash reports of [FB-1](../port-notes/FB-1.md#crash-reports). How to set it up, with the rights
the folder needs: [collect-crash-reports.md](../how-to/collect-crash-reports.md).

## 1. What stays

Each report is written on the computer first, always, whole, where it was (`%LOCALAPPDATA%\OpenPMS-Dental\CrashReports`, the newest 50). How a
crash ends, and what the user sees, does not change.

## 2. The setting

One folder for the practice: `CrashReportFolder` in the program's own settings (`forksetting`), blank for none, as before. It is no preference:
Open Dental does not have it.

- **Place: Setup > Advanced Setup > Data Paths**, below the other folders, with Browse. By [ui-organization.md](ui-organization.md): configuration
  for the computers and the network is in Advanced Setup (2.8), a subject with its own setup window keeps all its settings there (U2), and Data
  Paths is the window of the folders. No new window, menu entry or permission (Setup).
- **Beside the field:** what a copy holds and who can read it.
- **Checked when it is changed**, in the background and for at most 15 seconds: a whole path to a folder that exists, in which this user may make
  a file; no web address, no file, no device path. A mapped drive is turned into its network path, or refused when Windows does not say which. A folder
  on this computer's own drive, or inside somebody's Windows profile, is asked about first.
- **An OpenPMS API that does not know the setting yet** refuses it. It is therefore saved by itself, after everything else in the window; the
  window then says so beside the field and stays open.
- Each computer keeps the last folder it read (`copy-to.txt` beside the reports, for each Windows user), at each sign-in and when settings change,
  so a crash before the sign-in knows it too. A computer that never read it keeps its copies until it has.

## 3. The copy

A copy leaves the computer, so it is a text of its own, made beside the report from the same facts, and names the local file.

| Part | In the copy |
|---|---|
| Exception type, HResult, stack, each inner exception | as it is |
| Message that is one of a list of .NET's known sentences (`CrashReportMask`: "Object reference not set...", "Could not find file '...'") | the sentence, without the value in it; names of types and arguments stay |
| An answer of the OpenPMS API (`ApiException`), and `NoDatabaseException` | what the program makes itself of codes, numbers and the names of methods: the log line (`ToLogLine`), and which method asked |
| Every other message, whoever made it (the program, a library, COM, .NET) | left out: it can name a patient, with or without quotation marks. The type and the HResult stay. Of the database's: the error's number |
| `Exception.Data`, `Exception.Source` | how many entries; no key, value or source |
| Program state, last actions | as they are: numbers and type names |
| Windows user | left out; the computer's name stays |
| The last 200 lines of this run's OpenPmsApi log | operations and statuses, without what stands between quotation marks or after "Value:", "Key:" or a JSON "Path:", without paths, file names and e-mail addresses; kept in memory, so that another run's lines are not among them. The local report has them too |

**How it goes.** The copy waits in `CrashReports\ToCopy` (at most 50). A background thread creates it in the practice's folder and then deletes the waiting
one; nothing waits for that thread, so a folder that is slow or gone holds up neither the program nor its end. What was not copied is tried again with
the next report, at the next start and after each sign-in. A copy is only ever **created** (`CreateNew`): the folder is not listed, and nothing in it is opened, renamed,
changed or deleted, so the right to create files is enough. Its name has the computer, the time to the millisecond and the process
(`crash-<computer>-20261231-131502-123-4711.txt`), so two computers never meet. A name that is there already is a copy made earlier. A write that failed
half-way is tried once more under the name with `-2`.

## 4. A program that does not answer

When Windows ends a program ("Not responding"), nothing of it can run any more, so the report is made before. A thread asks the main window every
5 seconds for a sign of life. After 10 seconds without one it writes what it knows on the computer; after one minute that becomes a report and is
copied. If the window answers in between, it is deleted. If the program is ended while it waits, the next start finds it and makes it the report. At most three for each run;
a computer that slept is not taken for a frozen program, since the thread's own steps are counted, not the clock.

The report says: how long, the last actions, the log's last lines, the process's memory and handles, whether the main thread was busy or waiting, and
for what kind of thing. **It cannot say where in the program it stood:** .NET gives no thread's stack to another thread, and a memory dump
would hold patient data. A program that is ended while it answers, or a computer without power, leaves no report.

## 5. Tests

`CrashReportCopyTests`: the folder gone and back, no right to write, two computers and two programs at once, a folder that does not answer, a crash before the
sign-in, blank, a folder in which files can only be created. `CrashReportTextTests`: a made-up name in every place of an exception, in none of the copy. `CrashFreezeTests`.
`CrashFolderCheckTests`. The window against a server with and without the setting: `CrashFolderWindowTests`.
