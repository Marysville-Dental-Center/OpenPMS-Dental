# When a test is red

What complete runs of the 142 test projects taught in December 2026: how to find out whether the test or the program is wrong, the causes that came back, and how to write a test that stays green. How the tests run is in [testing.md](testing.md).

## Before you say whose fault it is

1. **Read the message to its end.** "Two requests too many" says little; that both ask for the same two records says that a window of an earlier test is still open.
2. **Green alone explains nothing.** It only says that the red depends on the order, the load or the time. Write that down, and look for which of them it is.
3. **A cause is proven when the correction shows it:** a test that is wrong turns green with the corrected line, and a cure of the program has a test that is red without it. Try both, on the same build. Until then write "by the code, not tried".
4. **The test can be wrong and still have found something.** A test clicked the wrong column, and the program crashed on what came next. Correct the test, and look at the crash by itself.
5. **An unexplained red stays on the list as unexplained,** with how often it came in how many runs.

## What it was

| What you see | What it was | What to do |
|---|---|---|
| Red only today: the 31st, the last day of a year, the day after a run began | the test counts from `DateTime.Now` | see [Dates](#dates) |
| Two sides of a comparison differ by one day | the run went over midnight | run it again whole; it counts only then |
| A few requests more than expected, of another window | an earlier test disposed of a window without closing it. Its screen lives on and asks again, at the latest when the day changes | `Close()` before `Dispose()` |
| "The current user has been removed from the cache", or somebody else is signed in, now and then | `Security.CurUser` belongs to the thread where one was set. A test with `[Timeout]` runs on a thread of the pool, which an earlier test used | the suite's set-up before each test clears it (`UserOfThreadTests` in `OpenPmsApiTests`); another suite with such tests needs the same |
| "is being used by another process" at the end of a test | the program still writes in the background | try the delete again for some seconds |
| "was missing required properties" | the stand-in's answer lacks a member that the specification requires | give the made-up answer all of them, as the service does |
| A row has the time of now, not the one that the test gave it | the insert stamps the column (`DateTEntry`, `DateTStamp`) | `UPDATE` it after the insert |
| "Table ... doesn't exist" | only Open Dental's own office has the table (`SchemaVerifier.ArrayHqOnlyTables`) | test the window without its Load |
| A test that reads the source is red after code was moved | what it looks for is in a shared method now | follow each way by hand first, then teach the test the new place |
| A test that calls every method of a kind stops at a new one | a parameter that it can't make, such as a function | leave that overload out, with the reason |
| "Too many connections" | MariaDB allows 151; a complete run needs several hundred | `max_connections` ([new-computer.md](new-computer.md#2-mariadb-1011-for-this-computer-only)) |
| "did not answer in 00:03:00", a window that stood still for 0.3 seconds | the computer had no memory or processor left | repeat it alone |
| Nothing gets onto the clipboard, or a window of another program covers the one under test | the screen is locked | such a test needs somebody at the computer; name it as not answered |

## Writing one that stays green

### Dates

- **A fixed date where the program allows it,** `new DateTime(2026,3,31)`. Else `DateTime.Today`, never `DateTime.Now`: stored dates have no time, and today at 3 PM is behind "today" as the last day of a year.
- **Think of the 31st.** `Today.AddMonths(-3)` is a 30th then. The last 30 days are the whole month. Tomorrow can be another year, with new maximums and deductibles.
- **Take the date once** and count everything from it, so that a run over midnight has one day.
- **Then write one test that does have a time of day.** Tests that use days only stay green while the program is wrong: a discount plan counted as ended at 9 AM of its last day, since the visit has a time and the plan's last day has none. Compare a day with a day (`.Date`) wherever a visit, or a procedure that isn't stored yet, meets a plan's dates.

### Windows, threads, files

- Close a window as the program does. What a window lets go only in `FormClosed` it keeps when it is disposed of; better that it lets go in both.
- A helper that remembers the user and puts them back at its end also puts back one that was left there by mistake. Begin with nobody, or with your own.
- A test removes what it makes, also when it fails.

### A test that is green and proves nothing

- **It begins after the fault.** A test that is handed a connection, a user or a drawn window can't find what goes wrong before that. Say in the test's summary where it begins, and have one test that begins at the beginning ([the start](testing.md#the-start-slow-answers-and-the-settings-of-a-practice)).
- **It answers for the program.** A guard that throws in the place of a missing database shows that the program asks, not what then happens to whoever sits there.
- **It is quicker than any practice.** Hold the answer back, look at what stands there, and let it go.
- **It swallowed the reason.** "No answer" was the state of a Windows account, and an overflow in the program's own code was why. A `catch` that turns an exception into a state writes the kind of exception into the log.

### What to look for in the program

These were found by tests that were about something else:

- **A message that says "Refresh the module":** does the refresh work in the same case?
- **A row that names another one that is gone** (a coverage without its subscription): each place that draws, prints or counts from it, not only the click.
- **A loop over files or records:** what is asked after the `try` ends the loop for all that follow.
- **"A password is stored":** can the button that needs it still get it?

## A complete run

- **A red never stops it,** and nothing is corrected while it runs. At the end each red is repeated alone, one after the other, and one list says what each was.
- **Nothing beside it.** A single repeat beside a full run took the last memory, and other tests failed. Even a question to `information_schema` about every database's tables takes minutes then.
- **The longest first:** `OpenPmsApiTests` and `BPROCTests` take 35 to 50 minutes each beside the others, and 2.5 to 3 GB of memory each. With 16 GB, start another project only while 2.5 GB are free and the processor has room. All projects together: a little more than an hour with 12 threads.
- **Compare each project's number of tests with the run before.** Fewer means that a test got lost, for example in a merge; a test that is gone is never red. Before a push after a merge or rebase, compare the names too:

```sh
git grep -h -o -E 'public (async Task|void) \w+' origin/main -- tests NoHqTests UnitTests | sort -u > before.txt
git grep -h -o -E 'public (async Task|void) \w+' HEAD -- tests NoHqTests UnitTests | sort -u > after.txt
comm -23 before.txt after.txt
```

- **Stop it between two projects,** not in the middle of one. A run that is killed leaves its databases. Their names carry the start in UTC and the process number (`..._261231080455_25492_...`), so what belongs to it can be told: end only processes that you started, by their number, and drop only databases of a process that is gone.
- **Say what was not answered,** beside what was red: skipped tests, a locked screen, a file that this computer doesn't have.
