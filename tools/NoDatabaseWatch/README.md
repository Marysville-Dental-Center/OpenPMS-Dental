# NoDatabaseWatch: what the program still asks the database

For tests only; it is no part of the program and is never shipped. While a test reads areas through the OpenPMS API, it notes every command that still goes to the database: the window, the method that
asked, the tables, and the way between them ([api-reads.md, Proof](../../docs/specs/api-reads.md#10-proof)). A window is done when its tests leave no row of kind `Window` or `Thread`.

Neither the program nor a test project is changed for it: .NET loads it into each process that has its path in the environment. So it works with every suite, with the processes of the API trial, and with the
program itself.

## Use

```powershell
dotnet build tools\NoDatabaseWatch                                          # once; again when it changed
$env:DOTNET_STARTUP_HOOKS="$PWD\tools\NoDatabaseWatch\bin\Debug\NoDatabaseWatch.dll"
$env:OPMS_NO_DATABASE='C:\temp\no-database'                                 # the folder for the lists
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Targeted -Include OpenPmsApiTests -Platform x64
python -I tools\NoDatabaseWatch\show.py C:\temp\no-database                 # by window; words behind it choose: FormAdjust ControlAppt
Remove-Item Env:DOTNET_STARTUP_HOOKS,Env:OPMS_NO_DATABASE
```

`OPMS_NO_DATABASE_STOP=1` besides: a question of the program is also refused, with an error that names who asked, as if there were no database. The first one then ends the window's work, so begin without it.

## The list

One `.tsv` file for each process, written again at each new row.

| Kind | What it means | What to do |
|---|---|---|
| `Window` | a window or a control asked, and every area that its way asks about is on | the work that is left |
| `Thread` | a thread of the program asked, with no window on its stack | the same |
| `AreaOff` | as these, but on the way stands a question about an area that the test has not switched on; the column names it | switch the area on in the test, or leave it to the area's own tests |
| `Test` | the test called a method of the program itself: it arranges, checks, or tries that method | nothing; for a reader that is itself the subject, a look |
| `Direct` | a window asked while the test reads nothing through the API: today's way | nothing. It shows that the tests work with this window; one with `Direct` rows and no `Window` row asks nothing any more in these tests, if it also has `Api` rows |
| `Api` | a window made a call of the OpenPMS API while something is read through it | nothing. It shows that the tests came through this method with reading on |
| `Unclear` | the stack could not be read | the column "Asked by" has the error |

`Way` goes from the method that asked up to the window's. The tables are named, never a value.

## What it does not see

- A test that reads nothing through the API (`ApiRouting.FuncIsReadRoutedOverride` not set, or false for every area) leaves only `Direct` rows.
- What no test does, it can't note.
- A command that .NET sends on another thread than the window's (an `await` before it) counts as `Thread`; its `Way` still names the method.
- A stand-in that answers from the database through the program's own methods is the test's, not the window's.
