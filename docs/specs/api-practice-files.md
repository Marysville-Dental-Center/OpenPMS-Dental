# Practice files through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0; design accepted 2026-12-29, built in the order at the end. Patients' images are [api-images-forms.md](api-images-forms.md); what may stay in the shared folder at first is [api-reads.md](api-reads.md), section 9.

**Goal.** The files that the program keeps in its shared folder for the practice, not for a patient, come from the OpenPMS API and go to it: letter templates, pictures of sheets, e-mails and the wiki, backgrounds of claim forms, blank forms. A workstation then needs neither the folder nor the password of a cloud store for them. What a person or another program of that computer works with stays a file of that computer.

## What each window reads and writes

"There" means that the specification has it: `listPracticeFiles`, `getPracticeFile` and `uploadPracticeFile`, with a `PracticeFolder`. The number leads to "What was asked for".

| Window | Today | Through the API | Asked for |
|---|---|---|---|
| Letter Merge: Print, Preview | opens the template in the folder of `LetterMergePath`; writes the data file, one patient's data, beside it; Word joins them | template there; the data file, and a copy of the template, in a working folder of this computer, one for each merge | |
| Letter Merge: Create Data File, View Data File | the same data file, which stays in the shared folder | in the working folder; the window says where it is | |
| Letter Merge: Edit Template | Word opens the shared file | a working copy; each save goes back with `Replaces` | 1 |
| Letter Merge Edit: Browse, New | file dialog in the folder; writes an empty template | list and upload there | |
| Chart letters: new letter | reads the template | there | |
| Sheet setup: Image field | list, import, preview | there | |
| Sheets on the screen, on paper, as PDF | opens each picture while it draws; the clinic's own when it has one | there, with `ClinicNum`, fetched before the drawing | |
| Edit E-mail, Edit Wiki Page: Image | list with search, import, preview | there (`EmailImages`, `Wiki`) | |
| E-mail and wiki: check before saving, preview, sending | looks whether each picture is there, and shows it | there | |
| Wiki: links to files and folders of the network | Windows opens them | as today: the computer opens them itself | |
| Wiki: links into a cloud store (Dropbox, SFTP) | picks any file or folder of the store, and opens it | a link opens the file of that name in the wiki's own folder; one that leads elsewhere says that the file isn't in the wiki's folder. No list for picking one: the wiki leaves the program ([wiki-removal.md](wiki-removal.md)) | 2 |
| Wiki: read-only copy | writes pages, pictures and linked files of the wiki's folder into a folder the practice chose | pictures and linked files there; the copy is still written by the computer, because it is for the time when the server is away | 2 |
| Claim form setup, claim printing | opens the background in the store's root by the name typed in | there (`ClaimForms`) | |
| Images: Forms menu | lists the blank forms; copies one into the chart | there (`Forms`); the copy is `uploadDocumentFile` and `createDocument` | |
| Start of the program | closes when the folder is not there; with a cloud store it says so and goes on | asks the API whether the store answers; when it says no, the program says so and goes on, because another path on this computer would not help | 3 |
| Data Paths (setup) | the paths, as settings; Save needs a folder that this computer reaches | saved as today, and a changed path is checked as today; the other settings can be saved on a computer that doesn't reach the folder. After a change of the letter templates' path it says when the API doesn't serve that folder | |
| Database Maintenance, Redundant Indexes | adds the result to one log file a day, for all computers (`DBMLogs`, `DropIndexLogs`) | as today until both are the server's, which records its own runs; dropping an index is a change of the database's structure, a tool on the server ([api-reads.md](api-reads.md), section 9) | 4 |
| A printer set up to print into a file | writes the file into the store's root | into the export folder, with or without the API; a Save window when none is set | |

## What stays on the workstation

- **Export folder** (`ExportPath`): only where a Save or Open window starts. No change.
- **Claim attachments' export folder:** the computer still writes there; the files come from `getClaimAttachFile`.
- **Clearinghouse files.** The folders for claims and reports are used only while the program sends claims through its own connections. The files are then between this computer and the other program or the clearinghouse; what was sent goes to the API with `finishLegacyClaimSend`, and each report with `importLegacyReport`. The archive folder stays. Nothing is missing.
- **Backup** copies the folder itself: it is run where the folder can be reached.
- **Plug-ins** are programs. They are taken from the folder, or put on the computer, and never come from the API.
- **Sounds** are kept in the database with the messaging buttons, not in a folder.

## What ends

| Files | Why |
|---|---|
| Report files (`.rdl`) | end with the user's own SQL (api-reads.md, 9.1) |
| Statements' history (`EHG_History`) | the API sends the statements, and keeps the run |
| Results of recurring charges (`PayConnect`, `PaySimple`) | the API runs them; the result is in the run |

## Rules

1. **Switch.** All of it is on where the images area is read through the API. With the store in a folder, on an SFTP server or in Dropbox the server serves every kind once its setting `Files.AcceptsFiles` is on, the letter templates too when their folder is in the store. While it answers `files_not_accepted`, or `store_not_folder` because the files are kept in the database, the program goes on as today. Letter templates: it opens their folder itself both when that is outside the store (`folder_not_served`) and with `store_not_folder`.
2. **Nothing waits on the window's thread.** Before a sheet, a claim form or a page is drawn, its pictures are fetched in the background, all of them. Drawing itself asks nobody.
3. **Pictures are kept in memory** while the program runs, by folder, name and clinic. Each later use asks with `If-None-Match`, so an unchanged one costs no transfer; within a minute of the last answer nothing is asked, so a changed picture shows within a minute.
4. **A picture that isn't there** (`file_missing`) is treated as today: a sheet leaves the field empty, a claim prints without its background, the claim form setup says so, an e-mail or a page can't be saved with it. When the API doesn't answer and the picture was not read before, printing says so and stops: a sheet or a claim isn't printed without its picture as if it were right.
5. **Working copies** lie in a folder of the signed-in Windows user, as those of chart letters. A letter's data file is made for one merge, has a folder of its own, and is deleted afterwards; when Word still has it open, the next time Letter Merge or the program is opened. This holds for the program's own way too.
6. **A changed template** goes back with the fingerprint of the file the change began with. `file_changed`: somebody else changed it meanwhile; the window offers to keep the change under another name. Nothing is overwritten, and the working copy is kept until it is stored.
7. **Templates remember their data file.** Word keeps its path in the template and asks for it when it isn't there. The working copy of a `.docx`, `.docm`, `.dotx` or `.dotm` loses that note before Word opens it, and so does a changed template before it is stored. A `.doc` or `.dot` keeps it; the program tells Word not to ask, and gives it the data file itself.
8. **Names.** An import whose name is taken (`name_in_use`) asks for another name, as today.

## What staff would see

- Import and Browse show the program's own list instead of a Windows folder.
- A file that is no picture, or a template of an unusual type, is refused at import (`not_this_type`); today it was copied and never offered.
- Create Data File says where the file is and that it is deleted when Letter Merge closes. It is no longer in the shared folder.
- A printer set up to print into a file writes into the export folder, or asks where.

## Faults of today that this corrects

All three also for the program's own way, without the API.

- **Two computers that merge the same letter at the same moment** write the same data file, so a letter can be made from the other computer's data. Each merge gets a data file of its own.
- **The data file stays behind** in the shared folder after every merge. It is deleted afterwards. Files that earlier versions left there are not touched, because their names are the practice's own; the release notes say that they can be deleted.
- **A claim form's background is left out**, in the setup and in print, when its name ends in `.JPG`, `.jpeg` or `.png`, and nobody is told: only `.jpg`, `.gif` and `.emf` in small letters are drawn. Every picture is drawn now: a `.gif` fills its item, as before, an `.emf` keeps its size in pixels, and every other picture has the size that its resolution gives, as `.jpg` before.

## What was asked for

Answered on 2026-12-29; the specification has it with its next version.

1. **A letter template in a folder below** can be replaced: `PracticeFileNew.Name` may have folders with `LetterTemplates`, with `/` or a backslash, up to 255 characters in all. A file with the name of one of the folders is `name_in_use`. A server that doesn't know this yet refuses the change; it is then kept on the computer, as any that can't be stored.
2. **Files of the wiki that are no pictures** are answered by their name, a PDF as well as a picture. There is no list of them.
3. **The store's state** (`getDocumentStore`) is there for every signed-in member of staff; `Roots` and `QuarantineFolder` are left out without `ImagingModule`. `IsAvailable` can be left out just after the server's start: that means "not known", never "away", so the program doesn't close for it.
4. **Database Maintenance:** the server records each run of a check (who, when, which check, mode, count, outcome) and lists them (`listMaintenanceRuns`, permission `Setup`). Dropping redundant indexes becomes a command on the server.

**Not missing, but to be known:** nothing puts a blank form, a claim form's background or a clinic's own picture into the store except a person who opens the folder, today and with the API. As long as somebody can open it, nothing changes. If the folder is closed to staff one day, these need an upload, and all folders need a way to take a file away.

## Order of building

1. The calls and the kept pictures; sheets, e-mail and the wiki's pictures, claim forms, blank forms.
2. Letters, with the working copies and the data files.
3. The start of the program and Data Paths, with the client that has the store's state for every member of staff.
4. Print files into the export folder.

Each part has its tests: every answer above, the program's way when the server doesn't serve files, and two computers that merge or edit the same letter.
