# The wiki leaves the program (WIKI-REMOVE)

Status (2026-12-31): **the wiki has left the program, and its code too** (section 1, steps 1 and 2); the site and the links to it come later (section 4). The owner, 2026-12-22: "Just remove the wiki entirely. revamp it as an internal site." The site is designed and built by the OpenPMS
API's session, in Rust, as a component of its own ([decision](../decisions/owner-questions.md#the-new-wiki-first-answers-2026-12-22)).

## 1. Order

The site was to come first, and the program was to lose its wiki one release later. The owner changed that on 2026-12-30: "You should start work on the internal site and get rid of wiki"
([decision](../decisions/owner-questions.md#the-wiki-goes-before-its-site-is-ready-2026-12-30)).

1. **Built, with the release that works through the OpenPMS API.** Nothing opens a window of the wiki: the entry in Tools with its shortcut, the links in the menus of tasks, commlogs, notes and lists, the two permissions in the
   security tree, Wiki Search in Database Maintenance, the wiki's history in Remove Old Data and its pages in the search for invalid characters are gone. The lists in memory are without the master page and the lists' columns, so
   neither the database nor the service is asked for them. `[[Page]]` is plain text everywhere. In an e-mail `[[list:Name]]` goes out as it is typed; before, saving was refused when there was no such list.
2. **Built, in 1.0.2** (decided on 2026-12-31): what section 2 lists is deleted, as one piece. `WikiGoneTests` holds it.
3. The site goes live. **The old pages are brought over by a tool** (decided on 2026-12-31), which is a part of the site; it was to begin empty before (2026-12-22). The old pages, lists and
   files go only when the practice has seen them in the new site and says so.

## 2. What went

- The windows for pages, lists, drafts, history, search, setup, the comparison and incoming links, with their text box; the classes that read and wrote the wiki's tables and files, its search limit and its read-only copy; the draft that the
  log-off saved; the two hidden boxes in Backup's Remove Old Data; the tests, window layouts and lists of all of it.
- Of the text that the wiki shared with e-mail (`MarkupEdit`, `MarkupL`, `MarkupPictures`): the links to pages, files and folders, keywords, the zoom, the master page and the wiki's pictures. The browser's shared folder for pictures from cloud storage and
  its links with a scheme of their own had no other use and went too.
- The generated client had no operation of the wiki.
- The dictionary's custom words stay: the spell checker uses them everywhere.

## 3. What stays

- **E-mail's formatted text.** E-mail templates, autographs and messages use the same markup and the same code (`MarkupEdit`, `MarkupL`, `FormMarkupTableEdit` with `FrmWikiTableHeaders`, `FormImagePicker`). What an e-mail becomes is as before, and stored
  e-mails are shown as before.
- **The tables** (`wikipage`, `wikipagehist`, `wikilistheaderwidth`, `wikilisthist`, the wiki lists' own tables) and the files. They are Open Dental's schema and the practice's data: the program neither reads nor drops them.
- **The permission numbers, the `InvalidType` numbers, two preferences and the two kinds of a user's settings**, so that nothing stored changes its meaning.
- **The two rows of the read-only copy in `forksetting`**, where a practice has them. They keep their names in `ForkSettingKeys`; nothing reads them.
- **The text field of a certification** ("Wiki Page"), which opens nothing. Its name is the owner's to change.

## 4. What comes in its place

- A **Wiki** entry where the button is today opens the site in the browser. Its address is a setting of the practice; without one the entry is not shown.
- A `[[page]]` in a task, a commlog, a note or a job opens the site's `/page/<name>`; without an address it is plain text. A name that the site does not have yet offers to write that page there.

## 5. Checked before the code went

Every caller outside the wiki's own files: the log-off (`FormOpenDental`), Backup, `DbHelper`'s list of reserved column names, the security area's exceptions, the settings' keys, and e-mail's text and pictures. The steps of old versions
(`ConvertDatabases`), the schema's reference and Database Maintenance name the tables only in SQL or as text. The kiosk and Central Manager show nothing of it.
