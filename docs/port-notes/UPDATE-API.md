# UPDATE-API: the updater over the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [update-through-api.md](../specs/update-through-api.md). Built in parts, behind four switches, all of them on since version 1.0. The way back after a cut-off update holds without them.

## Built (2026-12-29)

- **The service as a source** (`OpenPmsDentalUpdater/ApiReleaseSource.cs`). `UpdaterReleaseSources.Open` gives the updater one source for a whole update: the OpenPMS API when it has a release to tell of, else the database, where the settings name one.
  `IsApiAsked` is the switch, on since version 1.0. The runner's checks are the same for both: the trusted key, the signature, known newer, the paths, every file.
  - `getPublishedRelease` is asked once, and its texts are used as of that one answer. `getProgramStatus` says whether a publish is running. The archives come in parts of 8 MiB and go on where they broke off, five tries for a part.
  - A service that is older, has no place for releases, does not know this computer or cannot be reached is no source: the database is, if there is one. After the service has answered, the database is not asked any more.
  - `release_not_ready` and `busy`: the updater waits as told and a little longer by chance, five minutes in all at most. Then the answer is `busy`.
  - A release that was replaced while it was read is read anew, three times at most.
- **A way back when the computer goes off in the middle** (`InterruptedInstall`, `ReleaseInstaller.PathMarker`, `WorkFolder`). Before the first file of the program folder is changed, the service writes a marker with the kept files and their SHA-256 onto the disk; it deletes it when the folder is whole. At its
  start the service puts the kept files back first. **Before, it emptied its folder first, and the kept files with it,** so a computer that had gone off in the middle stayed with files of two releases until somebody ran the setup.
  - Nothing is put back when one kept file is missing or changed, or when the marker names another folder or a path that no release has. It is tried again at each start and before the next update; until then no update begins, as it would overwrite the kept files.
  - The service's folder is made with rights for the system and the administrators alone, and looked at at each start: its owner, who may write, and no link or junction in its path. One that others may write to is not used and not touched, and the log says so.

The copier with an administrator works in that person's own temporary folder, so it writes no marker: nothing there may be copied later with the system's rights. A computer that goes off during its work is put right by the setup, as before.

- **Only signed releases** (`SignedReleasesOnly`, one file that the program and the copier share). `IsOn` is the switch, on since version 1.0, as it changes what an administrator may do. Then, on a computer that trusts a release key:
  - A release that is not signed with it, or wrongly, or with another key that nobody has confirmed, is installed by nobody. The program says what happened and who can help, enters it in the audit trail, and **goes on in its own release**: at the start, and when somebody comes back to a computer that was idle, where a new
    release closes the program otherwise. It does not ask about the same release again while it runs. A practice without a key goes on as today.
  - **The elevated copier checks the signature itself,** with the key from the registry, on a copy in a folder that only administrators can write to (`PrivateFolder`), right before that copy goes into the program folder. The program puts the published signature beside the download for it.
  - The release that turns the switch on comes to a computer through the program before it, which hands no signature over. The new copier can tell: programs that do have a mark in `OpenPmsDentalBusiness.dll` (`HandsOverReleaseSignature`, from this release on), and only behind those a missing signature means that the release has none.
  - A computer that does not hold the published key publishes nothing, and a failed signature can't be skipped any more.

- **Publishing through the service, switched off** (`ReleasePublisher`, and `ReleasesThroughApi` with the one switch for publishing, the release key and the refusals). The archives go in parts of 8 MiB, then the publish in one step; the service checks everything, writes the rows, the update history and the audit trail.
  - The service takes a publish only from a signed-in person with Update Install. The question that the update server asks at its start comes **right after the sign-in** then; without that right it waits for the next start. A silent run publishes nothing.
  - An archive that is built again has other bytes. So a publish that was cut off goes on with the same object, after the parts that arrived ("Try again now?"). After a refusal of the release itself it asks anew what is published, and builds anew.
  - The runtime is sent when it is another than the published one, and also when the service says that its own is not whole.
  - Create or Replace Release Key goes through `replaceReleaseKey`. A refused release is entered with the computer's certificate alone, as nobody has signed in yet when a computer updates.

- **The setup asks for the API's address, switched off** (`AskApiAddress` in `installer/OpenPmsDental.iss`). On an upgrade of a computer whose settings have no address it shows a page for it, which may stay blank. After the install the connection settings tool asks the server there
  (`/silent /apiaddress= /test`), with the certificates that the settings name, and saves the address only when it answers. The page of a first install is as it was.

## To come

- The list of computers that are still in an older release, before the access to the database is switched off. The service gets each computer's release with its heartbeat; an operation that lists them is not there yet.
- The texts of Help > Update and of the guides for the day the switches are turned (sections 5 and 6 of the design).

## Tests

`UpdaterServiceTests`: `ApiReleaseSourceTests` (a stand-in for the service), `InterruptedInstallTests`, `SignedReleasesOnlyTests` (each with the switch on, and that it is off), `ReleasePublisherTests` in `OpenPmsApiTests` (against the stand-in), `ApiAddressSwitchTests` in `DbConnectionSecurityTests`. Not tried with a computer that is really switched off, nor against the service itself. The setup script was not compiled where this was built (no Inno Setup there); `InstallerTests` read its text.
