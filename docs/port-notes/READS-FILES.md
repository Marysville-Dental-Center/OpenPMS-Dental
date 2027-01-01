# READS-FILES: the practice's own files through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

How the pictures of sheets, e-mails and the wiki, the backgrounds of claim forms, blank forms and letter templates are read and stored through the OpenPMS API. The design is [api-practice-files.md](../specs/api-practice-files.md).
Everything is built. It is on where the images area is read through the API (`ApiRouting.IsReadInThisBuild(ApiArea.Images)`), as it is since version 1.0. The corrections named below hold for the program's own way too.

## Where it is

| Part | What it does |
|---|---|
| `PracticeFiles` | asks for a file by folder, name and clinic, keeps it in memory, asks at most once a minute whether it changed; lists a folder; stores a new file or a changed template. "Null" says that the program opens its own folder |
| `PracticeFilesL` | shows a progress window while a call runs beside the window's thread |
| `SheetPictures`, `MarkupPictures`, `ClaimFormBackground`, `WikiFiles` | the pictures of sheets, of e-mails and wiki pages, of claim forms; the files that a wiki page links to |
| `LetterMergeFiles` | the files of one letter merge on this computer |
| `LetterTemplates`, `LetterTemplateEditSession`, `LetterTemplateL`, `LetterTemplateWord` | a template read, edited on this computer and put back over the version it began with |
| `PracticeStore` | the state of the server's store at the start of the program and in Data Paths |
| `PrintFilePath` | the file of a printer that prints into a file |

## When the program opens its own folder

| The server answers | For | The program |
|---|---|---|
| 409 `files_not_accepted` | every folder | goes on as without the API, and asks again after a minute |
| 409 `store_not_folder` (the files are kept in the database) | every folder | the same; a letter template's folder is opened by the computer itself |
| 409 `folder_not_served` (the letter templates lie outside the store) | letter templates | opens that folder itself |
| no answer, and the file was read before | pictures | uses it as it was read, and says so in the log |
| no answer, and the file was not read before | everything | says so and stops; a sheet or claim is not printed without its picture as if it were right |

## Corrected on the way

| What | Test |
|---|---|
| A claim form's background was left out, without a word, unless its name ended in `.jpg`, `.gif` or `.emf` in small letters | `PracticeFilesWindowTests` |
| A sheet on the screen showed the practice's picture where the printed one has the clinic's own | `PracticeFilesWindowTests` |
| With the images kept in the database, a sheet with the built-in picture "Patient Info.gif" was refused for the missing folder | `PracticeFilesTests` |
| Two computers that merged the same letter at the same time wrote one data file in the shared folder, and it stayed there | `LetterFilesTests`, `PracticeFilesWindowTests` |
| A printer that prints into a file wrote into the folder of the patients' images | `PracticeFilesWindowTests` |

## Decided differently from the program

| Before | Now |
|---|---|
| Wiki links into a cloud store open any file of it | a file of the wiki's folder; another one is "not in the wiki's folder" (through the API only) |
| The program closes at the start when this computer doesn't reach the folder | the server is asked instead: its folder being away is said, and the program goes on; not known yet is not "away" (through the API only) |
| Data Paths can't be saved on a computer that doesn't reach the folder | only a changed path is checked (through the API only) |
| A template opened in the shared folder stays open there for everyone | a copy on this computer; two people who change it at the same time are told, and nothing is overwritten (through the API only) |

## Not part of this

The trial that compares both ways of reading (`tests/ApiTrialTests`) compares what the database answers; these files come from a folder, so they have no read there. `PracticeFilesTests`,
`PracticeStoreTests` and `LetterFilesTests` try them, each with the server's answer and with the program's own folder.

The images of patients are [READS-IMAGES](READS-IMAGES.md). The pictures of an e-mail that is written with the web editor go with the e-mail itself.
