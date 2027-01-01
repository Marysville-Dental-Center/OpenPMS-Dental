# UPDATE-API: the update without the database

How a computer gets a release, and how the practice publishes one, once the program reads through the OpenPMS API only. Piece 3 of [RD-9](../port-notes/READS-RD9.md#7-the-order-in-the-program); it changes where [the updater service](update-service.md) reads, not what it trusts.
Reviewed 2026-12-29. Built, in version 1.0: [port note UPDATE-API](../port-notes/UPDATE-API.md).

## 1. Address and certificate

The updater reads the `FreeDentalConfig.xml` of the program folder, as today: `OpenPmsApi/Address`, `SslCa`, `ClientCertThumbprint`. It runs as LocalSystem and can use the computer's certificate. No secret is stored, and nothing new.

A changed address can at most lead to "no update": the signature and the rule that only a newer release is installed hold for whatever server answers.

## 2. One source for a whole update

`IReleaseRowSource` gets a second implementation, over `getPublishedRelease` and `downloadReleaseFiles`.

| What the service says | Then |
|---|---|
| The release | everything from there |
| It hasn't the operation (an older service), or it can't be reached | the database, where the settings still name one, and then everything from there |
| `release_not_ready`, `busy` | wait as told; no change of the source |
| Neither service nor database | the program stays in its release, says so in Help > Update, and asks at the next start |

Never a part from each. That a publish is running comes from `UpdateComputerName` of `getProgramStatus`, in place of the preference.

## 3. What is checked

The order stays: the key that this computer trusts; the signature over the manifest's bytes, read once; the release is known to be newer; the paths; the download, in parts of 8 MiB that go on where they stopped (`Range`, `If-Range`), into the service's own folder;
the SHA-256 of the archives and of every file; the release asked for again (`If-None-Match`), and begun anew when it was replaced, three times at most; no other service and no other session; the installation.

`ReleaseKey` in the answer is shown to people and trusted by nobody.

## 4. No half files

Today the files that are replaced are kept, and put back when a copy fails. When the computer goes off in the middle, nobody puts them back. So:

1. Before the first file the service writes a marker with the place of the kept files. It removes it after the release's manifest is written.
2. When it starts and finds a marker, it puts the kept files back before it does anything else. Cut off again, it begins again.
3. **Marker, kept files and download lie where only the system and the administrators can write.** The service sets the rights and checks them at each start: the owner, and no link or junction anywhere in the path. If the check fails it touches nothing and logs it.

**Back to an older release:** not by the updater. The practice publishes the older code under a higher number, or uses the setup.

## 5. Releases that are not signed

| On a computer that trusts a key | Then |
|---|---|
| No signature, or a wrong one | it ends there. The copier isn't offered, the service enters it in the audit trail (`logReleaseRefusal`), and the window says what happened, that the program goes on in its present release, and who can help |
| Signed as it should be, but refused for another reason: files here were changed, so it can't be told to be newer; another service or session; the updater itself changes | the copier with an administrator, as today. **The elevated copier checks the signature against the trusted key itself** |

While another publish is in the way (`publish_running`), the program says so in the service's words, with the seconds to wait where the service knows them. A publish that this computer broke off gives way seconds after its last part: the service knows the computer by its certificate and by the session's name, which is the computer's.

At publishing, `release_not_signed` is final, and the question whether to publish all the same goes. A practice without a key goes on as today: an administrator installs, until there is one.

**The question whether to trust a key** shows its fingerprint and says where to compare it. No is the answer that is preselected.

## 6. The release that changes over

Order: the service first, then the schema, then the release is published. Each computer still gets it from the database, with the updater it has. As it changes the updater, it goes through the copier, with an administrator once on each computer. From then on a computer asks the service first.

The service goes on writing the rows of `forkreleasepart` when a release is published, until the practice switches the program's access to the database off. That is a step of its own; before it the program lists the computers that are still in an older release, with their names and when they were last seen.

| Case | The way |
|---|---|
| Files of the program folder were changed | the copier with an administrator (section 5) |
| A new key that isn't confirmed on this computer | the question whether to trust it, then on. Without an administrator it stays in its release and says so |
| The key is lost | a new key on the update server, published in place of the old one; then as above. Until then nobody updates and everybody works |
| A key is published and this computer trusts none | the question first. After No it stays as it is |
| Off for months, and older than this release | its updater knows only the database: it works while the access is there. After that the setup, by an administrator |
| The setup, where the settings have no address of the service | it asks for it, checks that the server answers and that its certificate fits, and writes it only then. It can be left for later |

## 7. Tests

One each: both sources give the same installation; a service without the operation; a download that is cut off goes on; a release replaced during the download; never a part from each source; the marker found at a start, and found again after a second cut; a folder that a user can write to, or with a junction, is refused; no
signature with and without a trusted key; a wrong signature; the copier refuses an unsigned folder where a key is trusted; a foreign server that offers an older release with a good signature, and one signed with another key; the preselected answer; each case of section 6 that is the program's.
