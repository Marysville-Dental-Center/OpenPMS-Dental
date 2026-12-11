# Every text file UTF-8 (UTF8)

Status: built ([port note UTF8-1](../port-notes/UTF8-1.md)). The owner asked for an audit that gets every file to UTF-8 (2026-12-10).

## The problem

Most of the repository is UTF-8, but some files inherited from Open Dental were saved in Windows-1252 (a degree sign, curly quotes, en
dashes, French accents written as one byte each) and a few in UTF-16. They work today only by accident:

- **C# files.** The C# compiler reads a file without a byte order mark as UTF-8 and, when that fails, as the build computer's ANSI code
  page (Roslyn's fallback encoding). On a computer whose ANSI page is Windows-1252 the strings come out right; on any other code page, or a
  build where the fallback is UTF-8, every such byte would become U+FFFD. A compiled assembly of today was checked: its strings hold the
  intended characters (`Patient’s Age`, `District of Columbia` with a no-break space, the degree sign of the patient address search).
- **Files the program reads at run time.** `File.ReadAllText` without an encoding reads UTF-8, so a Windows-1252 file read that way loses
  its characters; a `.resx` file reference that names `Windows-1252` reads a file as that page, so a UTF-8 character in it comes out as
  two or three wrong ones.
- **Tools and reviews.** Git shows a UTF-16 file as binary (no diff, no blame), editors guess the encoding of a Windows-1252 file, and a
  tool that rewrites a file as UTF-8 silently turns those bytes into replacement characters.

## The rule

Every tracked text file is UTF-8, with or without a byte order mark. Binary files (a NUL byte in the first 8000 bytes, git's rule) are not
text. Further:

- A `.resx` file reference (`ResXFileRef`) that names an encoding names `utf-8`.
- A PowerShell script with non-ASCII text has the UTF-8 byte order mark (Windows PowerShell 5.1 reads a script without one in the ANSI
  code page). Scripts stay ASCII where they can.
- The git submodules under `third-party/` are other projects' files and are not read.
- A file that must stay in another encoding is named in the allow-list of `tools/check_utf8.py` with its reason.

## The conversion

`tools/check_utf8.py` lists every tracked text file that is not UTF-8, byte by byte, with the line and whether the byte sits in a C#
string or char literal, a comment, XML text or elsewhere. Each file's real encoding is decided from what its bytes mean (a degree sign
or a French word, not a guess); every file found was Windows-1252 or UTF-16.

`--convert` changes nothing but the encoding: it decodes the file's blob in the index as Windows-1252 (strict: a byte that page does not
define stops it) and writes it as UTF-8, and checks before writing that the text is the same, that every ASCII byte is unchanged (so the
line ends, mixed ones too, and the code are untouched) and that the byte order mark state is the same. A UTF-16 file becomes UTF-8 with a
byte order mark. The result is staged with `git -c core.autocrlf=false add`, so the checkout's line-end conversion never reaches the blob.

Every character that changes bytes inside a C# string is listed in the port note. For C# files the compiled strings do not change on a
Windows-1252 build computer (see above), so the conversion changes no behaviour there; it removes the dependence on the build computer's
code page. A file read at run time changes behaviour only where it was read wrongly before; each one is listed in the port note.

## Exceptions

- `tests/GoldenOutputTests/Fixtures/rdl-datasource-reference.dsr` is not text: the RDL engine's encrypted data source reference, kept byte
  for byte as the golden record of its known-answer test ([S3a-4](../port-notes/S3a-4.md)).
- `UnitTests/Properties/Resources.resx` keeps reading `UnitTests/Resources/dump.txt` (the legacy unit-test seed dump) as Windows-1252. The
  file is UTF-8, so its one non-ASCII row (the `GsmCharSet` preference, the GSM 03.38 alphabet) reaches the unit-test database double
  encoded. Reading it as UTF-8 would correct that test database, which may change what the SMS tests of the legacy suite see; that is a
  separate change with its own test run, left open here.

## The check

`python -I tools/check_utf8.py --check` fails on any tracked text file that breaks the rule and is not allowed, and on an allow-list entry
that is no longer needed. The Docs workflow runs it on every push to `main` and every pull request; [testing.md](../develop/testing.md)
describes it with the other checks.
