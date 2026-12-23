# The wiki leaves the program (WIKI-REMOVE)

Status (2026-12-22): design; not to be built before the internal site is in use. The owner, 2026-12-22: "Just remove the wiki entirely. revamp it as an internal site." The site is designed and built by the OpenPMS
API's session, in Rust, as a component of its own ([decision](../decisions/owner-questions.md#the-new-wiki-first-answers-2026-12-22)).

## 1. Order

1. The site goes live, empty: nothing of the present wiki is brought over (owner). Staff write there what they want to keep, reading the old pages in the program.
2. **One release later** the program loses its wiki. Its release notes say so a release ahead.

## 2. What goes

- The Wiki button and menu items, the windows for pages, lists, drafts, history, search, the master page and incoming links, their permissions (Wiki Admin, Wiki List Setup) in the security tree, the drag and drop from
  tasks and files, the maintenance checks, the wiki cache and its refresh signal, the API's wiki operations in the generated client, the tests of all of it, the window layouts and texts.
- The dictionary's custom words stay: the spell checker uses them everywhere.

## 3. What stays

- **E-mail's formatted text.** E-mail templates, autographs and messages use the same markup and the same code (`MarkupEdit`, `MarkupL`, `FormMarkupTableEdit`, `FormImagePicker`). It stays, without links to wiki pages
  and without the wiki's images as a source; stored e-mails are shown as before.
- **The tables** (`wikipage`, `wikipagehist`, `wikilistheaderwidth`, `wikilisthist`, the wiki lists' own tables) and the files. They are Open Dental's schema and the practice's data: the program neither reads nor drops them.
- **The permission numbers and `InvalidType` numbers**, so that nothing stored changes its meaning.

## 4. What comes in its place

- A **Wiki** entry where the button is today opens the site in the browser. Its address is a setting of the practice; without one the entry is not shown.
- A `[[page]]` in a task, a commlog, a note or a job opens the site's `/page/<name>`; without an address it is plain text. A name that the site does not have yet offers to write that page there.

## 5. To check before building

Every caller of the wiki's classes outside its own files (some thirty-five files name it); what the kiosk and Central Manager show; the API's own use of the tables (none is planned).
