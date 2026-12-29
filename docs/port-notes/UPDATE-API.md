# UPDATE-API: the updater over the OpenPMS API

Design: [update-through-api.md](../specs/update-through-api.md). Built in parts; nothing of it changes how a computer updates today but for the way back after a cut-off update.

## Built (2026-12-29)

- **The service as a source, switched off** (`OpenPmsDentalUpdater/ApiReleaseSource.cs`). `UpdaterReleaseSources.Open` gives the updater one source for a whole update: the OpenPMS API when it has a release to tell of, else the database, where the settings name one.
  `IsApiAsked` is false in this build; the release that changes over turns it on. The runner's checks are the same for both: the trusted key, the signature, known newer, the paths, every file.
  - `getPublishedRelease` is asked once, and its texts are used as of that one answer. `getProgramStatus` says whether a publish is running. The archives come in parts of 8 MiB and go on where they broke off, five tries for a part.
  - A service that is older, has no place for releases, does not know this computer or cannot be reached is no source: the database is, if there is one. After the service has answered, the database is not asked any more.
  - `release_not_ready` and `busy`: the updater waits as told and a little longer by chance, five minutes in all at most. Then the answer is `busy`.
  - A release that was replaced while it was read is read anew, three times at most.
- **A way back when the computer goes off in the middle** (`InterruptedInstall`, `ReleaseInstaller.PathMarker`, `WorkFolder`). Before the first file of the program folder is changed, the service writes a marker with the kept files and their SHA-256 onto the disk; it deletes it when the folder is whole. At its
  start the service puts the kept files back first. **Before, it emptied its folder first, and the kept files with it,** so a computer that had gone off in the middle stayed with files of two releases until somebody ran the setup.
  - Nothing is put back when one kept file is missing or changed, or when the marker names another folder or a path that no release has. It is tried again at each start and before the next update; until then no update begins, as it would overwrite the kept files.
  - The service's folder is made with rights for the system and the administrators alone, and looked at at each start: its owner, who may write, and no link or junction in its path. One that others may write to is not used and not touched, and the log says so.

The copier with an administrator works in that person's own temporary folder, so it writes no marker: nothing there may be copied later with the system's rights. A computer that goes off during its work is put right by the setup, as before.

## To come

Unsigned releases end on a computer that trusts a key, the elevated copier checks the signature itself, `logReleaseRefusal`, publishing through the service, the setup that asks for the address, and the list of computers that are still in an older release (sections 5 and 6 of the design).

## Tests

`UpdaterServiceTests`: `ApiReleaseSourceTests` (a stand-in for the service), `InterruptedInstallTests`. Not tried with a computer that is really switched off, nor against the service itself: that comes with publishing.
