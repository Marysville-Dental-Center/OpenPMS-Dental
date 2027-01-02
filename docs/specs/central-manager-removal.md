# The Central Manager leaves the source (CENTRAL-REMOVE)

Status (2027-01-01): **built, in 1.1.** Asked whether the old Central Manager, which shows several offices together, isn't part of the setup and can't work with the OpenPMS API server, shall leave the source now,
and a new one be built later in the web app, the owner answered: "yes" ([decision](../decisions/owner-questions.md#the-old-central-manager-goes-a-new-one-comes-in-both-programs-2027-01-01)).

Open Dental's Central Manager was a program of its own. It opened each office's database with an account there, searched patients over all offices, ran Production and Income for them, wrote a group's users, user groups, grants and lock date into
each office, and copied a patient as a sheet into another office's database, where nothing could finish it. An office has no such database account any more.

## 1. What comes in its place

One program for several offices, planned for the web app and the Windows program alike, over the offices' own servers. It has to have the patient transfer between offices, made fully functional (owner, 2026-12-22). Its design is still to be written
([roadmap](../roadmap.md#several-offices-together)).

## 2. What went

- **The project `CentralManager`** with its 20 windows, its place in the solution and the filter, its tests and its rows in the lists of windows and pictures.
- **What only it used:** the groups of its connections (`ConnectionGroup`, `ConnGroupAttach`), the list of connections and the encryption of their passwords in `CentralConnections`, the push of users, groups, grants and memberships, its readings without the lists in
  memory, its layout of a transfer, its way through the production reports, its category in Display Fields, and its mode of the security tree, the user list and Report Setup.
- **The guards in the program's own windows,** which left what it had written to it alone (section 3).

## 3. An office that once had one over it

What the tool wrote is the office's own now. The columns `UserNumCEMT` and `UserGroupNumCEMT` stay as they are, and nothing asks for them.

| Where | Before | Now |
|---|---|---|
| The log-on window | its users only after a tick in Show CEMT users | in the list with all others, as soon as the server names them |
| Setup, Security | its users in a window of their own (CEMT Users), where nothing could be changed; its groups nowhere | both in the lists, and changed like all others |
| Lists of users and of user groups elsewhere (default group, schools, reports, dashboards, maintenance) | without its own | with them |
| Windows Accounts | without its users | with them |
| One's own password, and a start password | "Use the CEMT tool" | changed here |
| The global lock in Global Security, Enterprise - General and Global Lock | closed while the tool kept it for itself (`CentralManagerSecurityLock`) | whoever has Security Admin changes it |
| An administrator without a password, when nobody has a way in | one of its users did not count | counts |
| A group for students or instructors | refused when one of its users was among them | moved like the others |
| Preferences, Main Window - Miscellaneous | the box Sync code for CEMT | gone |

**With a server before the one that treats them as all others** (1.0.0), these saves are refused by the server (`central_user`, `central_group`), and the window shows its words.

## 4. What stays

- **The tables** (`centralconnection`, `connectiongroup`, `conngroupattach`), the columns and the preferences. They are Open Dental's schema.
- **`CentralConnection`, `CentralConnectionBase`, `CentralConnections` and `ConnectionStore`.** In spite of their names they hold the connection of the program itself: the settings file, Choose Database, the report server.
- **The stored numbers and names:** the category 16 of display fields, the seven preferences, and `IsFromCentralManager`, which the API says of a user and of a group.
- **A patient's transfer that waits in an office as a sheet.** Its dates are read as they were written (`Sheet.IsCemtTransfer`).
- **The command line's `DomainUser`, `OdPassObfuscated` and `MySqlPassObfuscated`,** which the tool gave the program. Others can give them too; the passwords are an item of the [roadmap](../roadmap.md).

`CentralManagerGoneTests` holds sections 2 and 3.
