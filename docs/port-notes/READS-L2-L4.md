# READS-L2, READS-L4: the lists in memory come from the API and follow its events

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Two pieces of [reading through the OpenPMS API](../specs/api-reads.md#152-lists-in-memory-and-the-start-rd-1), on [READS-G4](READS-G4.md) and [READS-G6](READS-G6-G8.md). **Switched off:** the area `ReferenceData` is not in `ApiRouting.AreasReadInThisBuild`. The lists are read from the database as before, and nothing is asked
of the API. Its reader and the filling of the caches are the piece [L1](READS-L1.md).

## L2: where a list comes from

| | |
|---|---|
| `Api/IReferenceData.cs` | what L1 gives: the lists there are, one call, a list as rows, rows into the caches |
| `Api/ListsInMemory.cs` | the lists as they were answered, each with its version and its number. Asks for several in one call, fills the caches in use, keeps an older answer from replacing a newer one |
| `Cache/CacheLists.cs` | which lists an `InvalidType` stands for |
| `CacheAbs.GetTableFromCache` | the one place where a class's own list is filled |
| `Cache.GetCacheDs` | a refresh of several: one call for all of them |

- **A list is made into rows when it is first used.** The start asks for all lists in one call and pays for turning only those into rows that somebody looks at.
- **A cleared cache asks again,** with the version it had. When nothing changed, the rows are there already.
- **An error is never an empty list.** An answer without a list that was asked for is refused as a whole. A refresh that fails leaves the list as it was.
- **Another user:** `GroupPermissions`, `ProgramProperties` and `UserOdPrefs` hold only what the signed-in user may have. They are forgotten when the sign-in ends.
- **Preferences are two lists** (`Prefs`, and `PrefsOfJobs`, which changes every night) and one cache. They are always handed over together.
- **`Computers`** adds this computer to the database when its list is read directly. Through the API reading writes nothing; the first heartbeat adds it.
- **`FeeCache`** holds no list of its own (it works on fees it is given), so nothing changes there.

**One change that is in use now:** refreshing everything no longer reads `LimitedBetaFeatures`. Nothing in the program asks it anything. Its cache is cleared, and fills when somebody does ask.

## L4: the lists follow the events

`Api/ReferenceDataFollower.cs`, one for each sign-in's event stream, made and ended with it (`ApiLists.FollowIfOn`).

- **Which list an event concerns** is said by the specification's table of lists (`Events`). The program has no table of its own.
- **At most one call a second,** in the background, for all lists that are out of date by then, each with the version held. After an error or an answer that is behind the event it waits 1, 2, 5, 10, 30, then 60 seconds; when the stream is open again it asks at once.
- **Nothing is lost while the lists are loaded:** an event is noted with its number, and compared with the number of the answer. Events lost, or numbers that begin again: all lists held are asked for once, with their versions.
- **A list nobody has loaded costs nothing.** While nobody uses the computer nothing is asked.
- **Preferences:** an event names a preference by its key only. The rows before and after are compared, and the screens are told the names (`NotePreferencesChanged`), also of a preference that one clinic has another value for.
- **Rights:** when a permission, the signed-in user's groups or clinics, or their restriction to clinics changed, the lists that depend on the user are read again first. Then the screens are told (`NoteRightsChanged`), so they are drawn with the new rights.

## For the pieces that follow

- **L5:** make the stream (`ApiConnection.GetEvents`) before the lists are asked for. A session's opening asks preferences and clinics itself (`ApiConnection.GetClinicNum`); with the lists switched on that needs an order at sign-in.
- **Four lists have none in the API** (`ApiSubscriptions`, `ClinicErxs`, `EhrSummaryCcds`, `UserQueries`). When used they are still read from the database, and must be settled before the account goes.
- **Code that wants another user's settings or permissions** finds only the signed-in user's in memory and has to ask for them.

## Tests

`ListsInMemoryTests`, `CacheListsTests` and `ReferenceDataFollowerTests` in `tests/OpenPmsApiTests`, against `ListsStandIn`: every list by the methods of its own class, one call for a start and for a refresh, errors, another user, many threads at once; an event before, during and after the loading, a hundred events in a second (2 calls), events lost, another
series, an API that fails. That each cache filled from the API equals the one filled from the database, column by column, is tested with L1.

38 faults put into the code on purpose, one at a time, were each found by a test, eight of them only after a test was added or made stricter. One showed a fault of the code itself: a cache in use whose new rows could not be filled in kept its old rows until the list changed once more. It is emptied now, so its next use asks again or says the error.
