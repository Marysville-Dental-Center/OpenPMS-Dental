# MOVE-PRACTICE: an existing practice moves to the OpenPMS API server

**Status (2027-01-01): decided, and being built. What is there stands in section 8.** Until it is built and released, a practice with Open Dental or with a version before 1.0 stays where it is, as the
[release notes](../release-notes/v1.0.4.md) and the [guide](../how-to/move-from-open-dental.md) say. The questions are answered (section 11).

This is the program's half: the computers, what people read, and the yardstick by which the move is judged. The server's half (the copy, the conversion, the comparison) is designed in the server's own repository. Names of its commands below are
as planned there and can change.

## 1. In short

A practice's Open Dental database fits Open PMS. What was missing is the way from the old computer to the new Linux server. The server now gets that way: it **reads** the old database and the image folder over the practice's network, makes a copy,
converts the copy, and compares it with the original. Nothing is changed in the old system, so it is the way back.

| Who | Does | Does not |
|---|---|---|
| **The server** (`openpms-api-setup prepare`, `go --trial`, `go`) | asks what stands in the way, copies, converts, compares, starts, makes the first backup | touch a practice's computers |
| **The program, its setup and its scripts** | bring each computer to the new server, and back; tell people on the first day what is left to do | open the old database, or any database |
| **The adoption tool** (`tools/AdoptionValidation`) | converts made-up databases, so that the server's result can be compared with it, row by row | convert a practice's database |

**Why the server converts, and not our tool.** Only the OpenPMS API applies schema steps (decided on 2026-12-31). A practice is spared a second Windows tool, a tunnel and two conversions that could differ. And .NET is never run on Linux, where the new database is.

## 2. Who can come

| From | | Why |
|---|---|---|
| Open PMS 0.5.3 | first | its database needs no conversion, only the later steps |
| Open Dental 26.2.x | second | Open Dental's stable version, where most practices arrive that update |
| Open Dental 25.3.48, also labelled 25.3.47 with 25.3.54 | third | the version for which the tool and the [runbook](../admin/adoption-runbook.md) were written |
| Open Dental 24.3.63 | no | update it to 26.2 first: its rows need two more steps, and there is no published structure to compare with |
| any other | no | update Open Dental to 26.2 first, or Open PMS to 0.5.3 |

Not at all, and said before anything is downloaded: no Windows domain; Canada; HL7 messages or eClinicalWorks; computers with a Windows before Windows 11 (or Windows Server 2022).

## 3. Before the day

### 3.1 What the practice finds out, and where

One question has one place. The server's `prepare` asks the old database and the image folder, as often as wanted, while people work. The program's pages say what no database can tell:

| What | Who says it |
|---|---|
| version, damage, shared e-mail addresses, users without a Windows account, stored passwords that have to be typed in again, missing image files, other programs that are connected | `prepare` |
| whether the practice can come at all (section 2), what ends, what Open Dental's own hosted services did, what to finish in the old program | the guide (section 7) |
| whether each computer is new enough, and whether it gets through to the server | `connect.cmd` on that computer |

### 3.2 What the program's side asks the server to look at too

These can stop a computer on the day, although the database is in order. Each becomes a line of `prepare`:

1. **The update server's name** (`WebServiceServerName`). In a practice with 0.5.3 only the computer that is named there may bring a newer version; on every other one the program says to begin there and ends. So that computer comes first (section 4.2). If it no longer exists, the name is changed in the
   old program before the day.
2. **A published release** (0.5.3 only). The setup replaces 0.5.3 only where the server's database names a release that is at least as new ([public-install.md, section 1](public-install.md#1-the-setup-where-an-earlier-version-is-installed)). A practice that never published one publishes it once, in the old program.
3. **Card companies** whose calls the server has to make ([the list](../admin/move-to-the-openpms-api.md#card-companies)).
4. **An archive.** Open Dental can move old entries into a second database (`ArchiveServerName`, `ArchiveDate`). They are not in the database that is copied (question 8).

## 4. The computers

### 4.1 One way for every computer

The folder that the server makes for the workstations, and `connect.cmd` in it ([public-install.md, section 3](public-install.md#3-a-computer-is-connected)), is the one way, whatever is on the computer:

| On the computer | Today | With this design |
|---|---|---|
| nothing of ours | installs and connects | the same |
| Open Dental | installs and connects, in a folder of its own. Open Dental is not touched | the same, and it says: "Open Dental is still on this computer. It is your way back: don't work in it" |
| version 1.0 or later | connects, or says that it is another practice's server | the same |
| a version before 1.0 | changes nothing | **with the setup in the folder:** runs it with the folder's address and certificates. The setup itself asks the server whether it may replace the old version, as it does by hand. If not, nothing is changed, and the reason is shown. Without the setup in the folder: as today (question 4) |

Nobody types an address, chooses a certificate or uninstalls anything. A computer is done when the script says **CONNECTED**.

**Before the day** `connect.cmd /look` changes nothing and says for one computer: Windows new enough, in the domain, runtime there, server reached (once it runs), what would be installed. It also names what waits only there: X-rays in Unassigned captures, photos that were not saved, clock punches. Those have to be filed in the old program first, since the new
server doesn't know them.

### 4.2 The order on the day

1. **The update server's computer first, alone.** The four figures are compared there, a patient is opened in each module, and an X-ray. To the question whether to publish this release: **Cancel**, as in the [guide](../admin/move-to-the-openpms-api.md#on-the-evening). Where Open Dental was, no release is published yet, and the first computer can be any: the conversion takes out the name of Open Dental's update server, which is often the old server. Else no computer could publish.
2. **The decision.** Until here one computer has to go back.
3. Publish. Then every other computer with `connect.cmd`, several at a time. A list on paper, by room: the program can't show computers that were never connected.

### 4.3 Going back, on a computer

| Was there | Then |
|---|---|
| Open Dental | it is still installed and knows its database. Uninstall Open PMS when there is time |
| 0.5.3 | its setup is run again. It needs the connection to the old database, which the new setup takes out of the settings. Before it does so, the connection settings tool copies the old settings file, the office CA and the record of the old certificate into a folder that only administrators can read, and leaves that certificate in the computer's store. `connect.cmd /back` uninstalls the new version, installs the 0.5.3 setup that lies in the folder, puts the files back, and deletes the copy |

The copy can hold a password. So it goes as soon as it isn't needed: with the next release on that computer, or after 30 days, whichever is first. The updater service has the tool look once a day. The message of the save says until when it is there. (Section 11, 3.)

**The old program after the decision.** Nobody removes it on the day. The practice stops the *service of the old database* and sets it to start by hand only: then the old program can't be opened by mistake on any computer, without visiting one. The guide says so, and the server says it at the end of `go`.

### 4.4 Computers that can't reach each other

The server reads the old database over the network, as the workstations do. Where only the old computer itself can (a firewall that nobody can change, a database that listens to nobody else), a script exports it there: `tools/move/Export-Practice.ps1`. It is second in order.

- It runs on the old computer, as an administrator, asks for the four answers of `FreeDentalConfig.xml` or reads them from it, and only reads the database, with every table locked.
- It writes the rows as the server's own copy gets them, and beside them for each table the count and the checksum, by the same rule. So the server proves a file as it proves a connection. An ordinary export is no substitute: it rounds some decimal figures and has nothing to compare with.
- The file is encrypted for the server's public key, which `prepare` prints. A stick that is lost then tells nobody anything.
- It uses the command line client that the old database server brought along. It contains no .NET program and no copy of our database code.

## 5. The first day

### 5.1 What everybody sees

| | From Open Dental | From 0.5.3 |
|---|---|---|
| Sign in | their Windows account. Open PMS opens without asking in their own Windows session ([sign in](../how-to/sign-in.md)) | the same, new for most |
| Patients, schedule, charts, accounts, images, claims | as they were, with the same numbers | the same |
| Look | the windows they know, in Open PMS' look | no change |
| Settings of this computer (printers, sensor, scanner) | kept, as long as the computer has the same name | the same |
| Permissions | as they were; those that Open Dental doesn't have are given by the rules of the [steps](../../OpenPmsDentalBusiness/Misc/ForkMigrations/README.md) | as they were |
| Anything that sends by itself | off, until a person turns it on | off |

### 5.2 What is left to do: in the Alerts window

After a move some work is left that only a person can do. It isn't a paper list and no new window: the Alerts window is the one work list, and its **Open** goes to the place ([ALERT-OPEN](alert-open-targets.md)). The server raises these after `go`, to the user groups with Setup; each one goes by itself when the thing is done.

| Alert | Open goes to | Gone when |
|---|---|---|
| "Type in the password of (clearinghouse, program link, statement service) again. It could not come over from Open Dental." One for each | its setup window | one is stored |
| "Sign in again for (e-mail address)" | Edit Email Address, on that address | it has a sign-in |
| "(Number) users have no Windows account and can't sign in" | Security, Windows Accounts | none is left, or they are hidden |
| "Nothing is sent by itself yet: reminders, statements, claim reports ..." | Workflow | each job was turned on, or a person says that it stays off |
| "(Number) images have no file. They could not be opened in the old program either" | nothing: the alert names the first ones by patient and date, and the server's report has all | a person marks it as done |
| "Claims go out through (clearinghouse). Send one and look for its report" | Insurance Claims | a report came |

**The program's part:** the texts are the server's. One window is new for `OpenSetup`: Windows Accounts (Security Admin, as its menu). The others are there.

**No new operation is needed:** they are alerts as others are, and the specification gets one more value of `SetupWindow`.

### 5.3 What ends, and where it is then

| In the old program | In the new one |
|---|---|
| saved queries (User Query) | no window opens them. `go` writes them into one text file, with their names, for whoever makes reports, in a folder that only administrators can read (section 11, 6) |
| report files of the practice's own (RDL) | the built-in reports; the files stay where they are |
| the wiki | its pages stay stored. From 0.5.3: a copy that can be read in a browser, made before the day ([how](../admin/move-to-the-openpms-api.md#what-is-gone-and-what-takes-its-place)). From Open Dental: print or copy the pages that are used |
| Open Dental's hosted services (texts, online booking, patient portal, electronic prescriptions by Open Dental's account) | they end with the old program. The practice arranges others before the day |
| plug-ins, tables and columns that somebody added | not taken over. `prepare` names them |

### 5.4 Claims

A practice from Open Dental has its own clearinghouse, with a contract. Step 2026121401 makes **OpenPMS API** the default, which helps only where the server has a clearinghouse. So for a practice from Open Dental the server keeps the practice's own as the default and turns on **Legacy Open Dental claims**
([legacy-claims-sending.md](legacy-claims-sending.md)): the program sends as Open Dental did, once the clearinghouse's password is typed in. The step isn't changed; the server puts both settings back after it, and the yardstick expects that. (Question 1.)

## 6. The yardstick

The conversion is right when the server makes of a database **the same rows** as our tool does. Our tool has the program's own steps, and its checks compare every row with the original. So it stays, as a tool for developers; the practice never meets it.

### 6.1 What stays, and what ends

| Part of `AdoptionValidation` | |
|---|---|
| `rehearse`, `copy`, `adopt` with the row check, `migration-preview`, `startup-check`, `credentials` | stay, for made-up databases. They make the expected result |
| the plans behind the preview (report rows, Insurance History, permissions, stock, discontinued links) | stay. Each says what one step should do, by itself |
| `SyntheticData` with `validate` and `compare` (money, aging, payment plans, estimates, appointments) | stay |
| `connections`, `float-check`, `restore`, the dry run, and the [runbook](../admin/adoption-runbook.md) as the way for a practice | end when the server's way is released. The runbook then becomes a page for developers: what adoption changes, and why |

It is in no release, and never was (question 7).

### 6.2 New: `same-result`

`AdoptionValidation same-result --expected <adopted by the tool> --actual <converted by the server>`. Both lie on a local MariaDB. It reads only, and ends with 0 when:

1. both have the structure of `SchemaVerifier`'s reference: tables, columns, types, defaults, NULL, **keys**, engine, character set;
2. every table has the same rows, compared by its key and every column;
3. rows that a step *adds* are compared by what they say and not by their number, since two ways of adding them may number them differently;
4. the differences are on a short list with a reason each: the times of the run (`ForkAdoptedFrom`, the Audit Trail's entry, `insbluebook.DateTStamp`, `RepeatChargeQuarterlyThreeMonths`), and the claims settings of section 5.4. Anything else is named by table, column and number, never by value;
5. the next number of each table (`AUTO_INCREMENT`) isn't lower. A lower one gives the number of a deleted record to a new one, and old Audit Trail entries would then speak of the wrong record.

### 6.3 The made-up databases

Three, made by `SyntheticData` and the fixture, each as it is before and after our tool: **26.2**, **25.3.48**, and **0.5.3** (before only). They go to the server's session as exports, never into a repository. Each holds at least one case of every step of 6.4 and one for which the step does nothing, besides: shared and empty e-mail addresses in each status of a chart, a `NULL` payment note,
dates of zeros, texts in other alphabets and with line breaks, names of files with capitals, a clinic, a clearinghouse of the practice's own.

`AdoptionValidation examples` makes them, two practices of each version, with a list of what each step changes ([MOVE-PRACTICE](../port-notes/MOVE-PRACTICE.md)). The row check and the preview of `rehearse` are written for 25.3.48; for 26.2 that list takes their place. The files are made anew whenever a step changes.

### 6.4 The steps that are written in C#

The server makes the structure at once and has to do what these do to the *rows*. From step 2026112801 on they are SQL files that it applies itself ([list](../../OpenPmsDentalBusiness/Misc/ForkMigrations/README.md#steps-and-order)).

| Step | What it does to rows | 25.3.48 | 26.2 |
|---|---|---|---|
| 2026101971 | names three report rows as this program knows them | yes | yes |
| 2026102401, 2026102402 | the new columns hold their defaults in old rows, but `evaluation.GradeOverride` -1; the day on which an insurance check was assigned gets the time 0:00 | yes | no |
| 2026102403 | a payment note that is `NULL` becomes empty | yes | no, where 26.2's definition allows none |
| 2026102501 | adds the settings of 25.4 and 26.1 that are missing; splits the blockout permission | both | only settings that are missing |
| 2026110101, 2026110781 | turn off two discontinued links, delete their buttons | yes | yes |
| 2026110103 | adds the UDS+ report's row and moves the later ones | yes | no |
| 2026110104 | makes code groups out of the Insurance History settings | yes | no |
| 2026110206, 2026112303 | give the permissions of maintenance and image presets | yes | yes |
| 2026110211 | writes the opening balance of each supply in stock | yes | yes |
| 2026110801 | fills in the blank patient arguments of the OrthoComposite link | only where the link is there | the same |
| 2026112451 | renames two properties of program links | yes | yes |

What `Adoption.Run` does around them (the version numbers, the update files, the addresses, the update server's name) stands in [Adopting a database](../develop/release-process.md#adopting-a-database). The columns 25.3.48 and 26.2 are read from the steps' conditions; the rehearsal of 6.3 proves them.

## 7. What a small practice does, step by step

This becomes the guide, two pages, in place of [Move from Open Dental](../how-to/move-from-open-dental.md). The example: one Windows computer has Open Dental's database and the image folder; five others work with it.

**Weeks before**

1. Look whether you can come (section 2). Set up the Windows domain, with an account for each person, if there is none. This is the largest piece of work, and the practice's computer company does it.
2. Update Open Dental to 26.2, if it has another version.
3. Set up the new server by its guide: a small computer with Linux, or a virtual one. The old computer stays as it is.
4. On the server: `sudo openpms-api-setup prepare`. It asks for the old computer's name, the database, its user and password (all four stand in `FreeDentalConfig.xml` in Open Dental's folder), and for the image folder. Put right what has **NO**, in Open Dental, and run it again. Most practices have to do one thing: give each patient an e-mail address of their own.
5. Collect what you will type in again: the passwords that `prepare` lists. Ask the makers of other programs that read the database.
6. One evening: `sudo openpms-api-setup go --trial`. It says how long it takes, and deletes its copy again.
7. On each computer: `connect.cmd /look`.

**The day,** a Friday afternoon for example

8. Finish in Open Dental: send the claims that wait, get the reports, settle card payments, file pictures. Write down four figures: the aging total, last month's production and income, tomorrow's appointments, one family's balance.
9. Close Open Dental everywhere, and stop its services.
10. On the server: `sudo openpms-api-setup go`. It copies, converts, compares and starts. When something isn't right it stops, says why, and Open Dental can be opened again.
11. Have the server make the folder for the workstations, with the setup in it. At **one** computer run `connect.cmd`, sign in, and compare the four figures. Open a patient in each module, and an X-ray.
12. **Decide.** To go back now, open Open Dental again. To stay: stop the old database's service on the old computer and set it to start by hand.
13. Publish, and run `connect.cmd` on the other computers.
14. Open **Alerts** and work through what is left: passwords first, then one test claim, then what sends by itself, one by one.

**The first weeks**

15. Look at **Alerts** every day. Keep the old computer as it is for as long as your state's rules on records and your accountant say. Its backup, too.

**From 0.5.3** the steps are the same, without 2, without the e-mail addresses and with few passwords. Step 11 begins at the update server's computer.

## 8. What is there, and what is to build

| | Part | State |
|---|---|---|
| 1 | The setup asks the server before it replaces a version before 1.0; `connect.cmd`; the file with an account's facts; `/check-start` | built ([PUBLIC-INSTALL](../port-notes/PUBLIC-INSTALL.md)) |
| 2 | The made-up 26.2, before and after (6.3) | built ([MOVE-PRACTICE](../port-notes/MOVE-PRACTICE.md)) |
| 3 | The made-up 25.3.48 in the same way | built. 0.5.3, which needs no conversion, is to do |
| 4 | `same-result` (6.2) | next |
| 5 | `connect.cmd` beside Open Dental, over a version before 1.0, and `/look` (4.1) | built ([public-install.md, section 3](public-install.md#3-a-computer-is-connected)) |
| 5a | `connect.cmd /back`, and the copy of the old settings (4.3) | built (the same) |
| 6 | Windows Accounts as a window that an alert opens (5.2) | built (`SetupWindow` = `WindowsAccounts`); the server raises the alert |
| 7 | The guide (section 7), and the pages that say "not yet" | with the release that can do it, and not before |
| 8 | `Export-Practice.ps1` (4.4) | after the first practices |

**Order with the server's half:** 0.5.3 needs parts 3 and 5. 26.2 needs 2 and 4, then 25.3.48.

## 9. Tests

- **`same-result`:** two equal databases; then one changed value, one row more, one less, a missing key, a lower next number, and a difference of the list: each found, or allowed, by name.
- **The expected results:** `rehearse` for 26.2 as for 25.3.48, twice, with the same outcome.
- **`connect.cmd`:** each row of 4.1 with the stand-ins of `ConnectWorkstationTests`; a setup that is refused by the server leaves the old version working; `/look` changes no file and no key of the registry; `/back` after an interrupted run.
- **The copy of the old settings:** only administrators can read it; it is gone after `/back`, after the next release, and after 30 days; no message and no log holds its content.
- **Alerts:** each opens its window, for a user with and without the permission.
- **By hand, before the release:** a Windows computer with a real Open Dental of made-up patients and a folder of images, a domain, five computers, and somebody who has only the guide.

## 10. Not covered

- Moving from any other program.
- Merging two practices, or moving into a server that has a practice already.
- Keeping the old program in use beside the new one. They don't share a database, and what is entered in one is not in the other.
- The opposite way: a database of Open PMS 1.0 or later back to Open Dental. Going back means the untouched original.

## 11. Decided (owner, 2027-01-01)

All nine as recommended ([the decision](../decisions/owner-questions.md#a-practice-with-open-dental-can-move-to-open-pms-2027-01-01)):

| | Question | Decided |
|---|---|---|
| 1 | Which clearinghouse does a practice from Open Dental begin with? | **Its own,** sent by the program (*Legacy Open Dental claims* on). Otherwise no claim goes out on the first day where the server has no clearinghouse |
| 2 | Which versions of Open Dental can come? | **26.2 and 25.3.48.** One with 24.3.63 updates Open Dental to 26.2 first: it would need two more steps and a reference that nobody publishes |
| 3 | May the setup keep the old connection on each computer for the way back? It can hold a password | **Yes,** readable by administrators only, and deleted after 30 days or with the next release, whichever is first |
| 4 | May `connect.cmd` replace the old version without a further question, once the server says that the practice has moved? | **Yes.** The person has started it as an administrator for just this |
| 5 | Does Open Dental stay installed on the computers? | **Yes,** until the practice removes it. Stopping the old database's service is enough to keep people out |
| 6 | Do saved queries come over as a text file? | **Yes,** in a folder that only administrators can read: a query's text can hold a name |
| 7 | Is `AdoptionValidation` offered for download as a second way? | **No.** Two ways would have to be kept equal, and the harder one is the one people would get wrong |
| 8 | Is Open Dental's archive database brought over? | **Not at first.** `prepare` says that there is one, and it stays readable on the old computer |
| 9 | When may our pages say "you can move"? | **After a practice has moved this way with one of its makers beside it,** and somebody else has followed the guide alone with made-up data |
