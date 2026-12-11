# UTF8-1: every text file UTF-8 (built)

Design: [utf8-everywhere.md](../specs/utf8-everywhere.md). The owner asked for an audit that gets every file to UTF-8 (2026-12-10). No visual
change, so no gallery; no schema change; the API client is not touched.

## The audit

`tools/check_utf8.py` (new) read every tracked file except the two git submodules: 15,962 files, of which 1,973 are binary by content
(`.png` 1,879, `.gif` 60, `.cur` 17, `.dll` 6, `.bmp` 4, `.ico` 4, `.jpg` 2, `.wav` 1) and 13,989 text. Of the text files, 40 were not
UTF-8 and 8 were UTF-16 (each with a byte order mark):

- **39 Windows-1252 files**, every byte checked against its meaning (degree sign, curly quotes, en and em dashes, no-break spaces, the
  section sign, French accents); none holds a byte that Windows-1252 leaves undefined, and none mixes UTF-8 with Windows-1252.
- **1 file that is not text**: `tests/GoldenOutputTests/Fixtures/rdl-datasource-reference.dsr`, the RDL engine's encrypted data source
  reference (random salt and ciphertext, no NUL byte by chance), the golden record of `CryptoKnownAnswerTests`
  ([S3a-4](S3a-4.md)). Left as it is and named in the script's allow-list.
- **8 UTF-16 files**: seven C# files (`ODToolBarButton.cs`, `ODToolBarButtonCollection.cs`, `GridCell.cs`, `GridColumn.cs`, `GridRow.cs`,
  `ListGridColumns.cs`, `Bridges/Iap.cs`), all ASCII, and `OpenPmsDental/Resources/canadiancarriers.txt`.

Every file with a UTF-8 byte order mark is valid UTF-8. The `.resx` file references were read as well: 85 named `Windows-1252`, 15
`utf-8`; of the 85, 82 files are ASCII, `PrefInfos.xml` has a UTF-8 byte order mark (which the reader follows), `Pearl.txt` was
Windows-1252 and `UnitTests/Resources/dump.txt` is UTF-8 with non-ASCII text. No PowerShell script has non-ASCII text without a byte
order mark.

## Done

- **Converted, 47 files**: the 39 Windows-1252 files to UTF-8 (`tools/check_utf8.py --convert`): from the index blob, line ends (two
  are LF files in a CRLF checkout) and byte order mark state unchanged, verified before writing that only the converted characters
  differ; the 8 UTF-16 files to UTF-8 with a byte order mark. Staged with `git -c core.autocrlf=false add`.
- **`.resx` file references**: the 84 `Windows-1252` references of `OpenPmsDentalBusiness/Properties/Resources.resx` (57),
  `OpenPmsDental/Properties/Resources.resx` (21) and `UnitTests/Properties/Resources.resx` (6) now name `utf-8`. Every file they name is
  ASCII, has a byte order mark or is the converted `Pearl.txt`, so no embedded string changes.
- **Two tests that read sources as Windows-1252** now read UTF-8: `tests/M2ERATests/HookSourceTests.cs` (reads `X835.cs`) and
  `tests/ReportTests/RdlRender.cs` (reads the program's report files the way its `.resx` does).
- **The check**: `python -I tools/check_utf8.py --check` (a non-UTF-8 text file, a UTF-16 file, a `.resx` reference in another encoding,
  a non-ASCII PowerShell script without a byte order mark, or an allow-list entry no longer needed fails it). The Docs workflow
  (`.github/workflows/docs.yml`) runs it as a second job, now on every push to `main` and every pull request; `docs/develop/testing.md`
  describes it.

## Left on purpose

- `tests/GoldenOutputTests/Fixtures/rdl-datasource-reference.dsr`: not text (above).
- `UnitTests/Properties/Resources.resx` still reads `UnitTests/Resources/dump.txt` as Windows-1252. The dump is UTF-8; its `GsmCharSet`
  preference row (the GSM 03.38 alphabet: `¡£¥§¿ÄÅÆÇÉÑØøÜßÖàäåæèéìñòöùüΔΦΓΛΩΠΨΣΘΞ` and `€`) reaches the legacy unit-test database double
  encoded (`Ã„` for `Ä`). Reading it as UTF-8 corrects that, but changes what the legacy SMS tests see; recommended as its own small
  change with a run of the UnitTests suite. Named in the script's `RESX_ALLOW` until then.

## Behaviour

**The C# files compile to the same strings.** The C# compiler reads a file without a byte order mark as UTF-8 and, when that fails, as
the build computer's ANSI code page; on a Windows-1252 computer the bytes therefore already came out as the intended characters. Checked
on an assembly built before the change (`OpenPmsDentalBusiness.dll`: `Patient’s Age`, `Worker’s Compensation`, `District of Columbia`
with a no-break space, and the degree sign of the address search, each present, none with U+FFFD) and on this build (the same four, the French CDAnet texts such as `Numéro de la famille absent ou invalide` and `Le prénom du patient`, and `Children’s Hospital` in `OpenPmsDentalBusiness.dll`, no `U+FFFD` in their place; `Pearl’s proprietary` in the embedded resource of `OpenPmsDental.dll`; the no-break space of `SetupWizard.cs` in `OpenPmsDental.dll`). What the
conversion removes is the dependence on the build computer's code page: on another code page the same bytes would have compiled to other
characters or U+FFFD.

**Files read at run time:**

- `OpenPmsDental/bin/Debug/ConversionFiles/convert_3_1_0.txt` (52 en dashes in payer names of `INSERT INTO electid` rows, lines 101 to 766):
  `ConvertDatabases.ExecuteFile` reads it with `File.ReadAllText`, which reads UTF-8, so each en dash reached the database as U+FFFD; now
  it is the en dash. **A behaviour change (a fix)** in SQL sent to the database, reached only when a database older than version 3.1 is
  upgraded.
- `OpenPmsDental/Resources/Pearl.txt` (one `’`): its `.resx` reference now says `utf-8`, so the embedded string is the same as before.
- `OpenPmsDental/Resources/canadiancarriers.txt`: embedded as `byte[]`, so its embedded bytes change (UTF-16 to UTF-8 with a byte order
  mark); nothing in the program reads that resource (only its generated property exists).

**Machine-readable output.** None of the strings below is written into an X12, CDAnet or HL7 message, a file format or a golden output: the
X12 strings are descriptions of codes shown to a person (835 remark codes, 277 status and facility codes, 271 benefit texts), the CDAnet
ones are French field names and error messages shown to a person, and `ConvertDatabases2.cs` holds Canadian carrier names in SQL of an
old upgrade step (`INSERT INTO tempcarriercanada`). Two places do reach SQL: `Patients.cs` lines 3470 and 3475 put `‘` and `’` into the
`REPLACE` of the patient name search, and line 1809 puts `°` into the address search pattern. Like every string here, they compile to the
same characters as before.

### The characters in C# strings

Before: the Windows-1252 byte, which the compiler read as the character shown. After: the same character, as UTF-8.

| File | Lines | Each character, on its lines |
|---|---|---|
| `OpenPmsDental/Forms/FormReplicationEdit.designer.cs` | 1 | no-break space: 150 |
| `OpenPmsDental/Misc/SetupWizard.cs` | 1 | no-break space: 416 |
| `OpenPmsDentalBusiness/Data Interface/EhrLabResults.cs` | 1 | no-break space: 178 |
| `OpenPmsDentalBusiness/Data Interface/EhrMeasures.cs` | 1 | ’: 747 |
| `OpenPmsDentalBusiness/Data Interface/Patients.cs` | 5 | °: 1809; ‘: 3460, 3461, 3470, 3475; ’: 3460, 3461, 3470, 3475 |
| `OpenPmsDentalBusiness/Eclaims/CCDField.cs` | 145 | é: 352, 379, 458, 470, 477, 489, 495, 501, 507, 513, 519, 525, 531, 564, 570, 589, 596, 615, 628, 647, 654, 661, 686, 692, 698, 725, 737, 771, 785, 791, 797, 804, 810, 816, 822, 829, 835, 847, 854, 860, 866, 878, 885, 891, 942, 970, 995, 1007, 1047, 1053, 1060, 1066, 1112, 1124, 1131, 1168, 1174, 1195, 1201, 1207, 1213, 1219, 1225, 1231, 1237, 1244, 1250, 1276, 1282, 1307, 1313, 1319, 1325, 1331, 1337, 1343, 1350, 1363, 1391, 1404, 1423, 1430, 1437, 1462, 1468, 1483, 1496, 1509, 1516, 1574, 1580, 1586, 1592, 1598, 1604, 1610, 1616, 1622, 1635, 1647, 1705, 1711, 1723, 1752, 1766, 1772, 1778, 1785, 1791, 1797, 1803, 1810, 1816, 1828, 1835, 1841, 1847, 1859, 1866, 1872, 1921, 1960, 1966, 1978, 1984, 2042, 2048, 2054, 2060, 2066, 2072, 2078; è: 385, 976, 1509, 1516; û: 673, 1449; É: 712, 752, 1699, 1738, 1903, 1915, 2004, 2030; à: 822, 1803; î: 1014 |
| `OpenPmsDentalBusiness/Eclaims/CCDerror.cs` | 89 | ’: 227, 313, 315, 325, 564, 586, 592; é: 346, 348, 350, 354, 356, 358, 360, 362, 364, 366, 368, 376, 378, 380, 384, 396, 398, 400, 402, 412, 416, 418, 424, 426, 430, 432, 434, 436, 438, 442, 444, 446, 452, 456, 458, 460, 462, 464, 466, 468, 470, 472, 476, 478, 480, 482, 486, 490, 492, 494, 496, 506, 508, 512, 514, 524, 528, 530, 534, 538, 546, 548, 554, 558, 562, 574, 576, 578, 584, 586, 590, 592, 594, 600, 602; à: 378, 416, 432, 452, 462, 492, 494, 524, 526, 530, 550, 552; è: 392, 438, 516, 528, 530, 550, 586, 614, 618; ê: 406, 464; ç: 432; É: 520 |
| `OpenPmsDentalBusiness/Misc/ConvertDatabases2.cs` | 8 | é: 4972, 4974, 4986, 4992, 5000, 5020, 5078; è: 4974, 5078; É: 5070 |
| `OpenPmsDentalBusiness/X12/EB271.cs` | 3 | ’: 784, 786, 789 |
| `OpenPmsDentalBusiness/X12/X271.cs` | 2 | ’: 149, 150 |
| `OpenPmsDentalBusiness/X12/X277.cs` | 13 | ’: 1830, 1904, 1906, 1908, 1910, 1912, 1914, 1916, 1918, 1920, 1968, 2082, 2110 |
| `OpenPmsDentalBusiness/X12/X835.cs` | 18 | ’: 2199, 2564, 2576, 2657, 2750, 2758, 2781, 2830, 2831, 2891, 3220, 3223, 3224; “: 2488, 2495, 2674, 2778; ”: 2488, 2495, 2674, 2778; §: 2839 |
| `UnitTests/UnitTests/ProceduresTests.cs` | 1 | no-break space: 1242 |

### The characters in C# comments (no effect on the program)

| File | Lines | Each character, on its lines |
|---|---|---|
| `CodeBase/Utilities/ODEnvironment.cs` | 2 | —: 54, 55 |
| `OpenPmsDentalBusiness/Data Interface/Patients.cs` | 3 | ’: 3457, 3479, 3489; ‘: 3479, 3489 |
| `OpenPmsDentalBusiness/Eclaims/CCDField.cs` | 2 | é: 554, 928 |
| `OpenPmsDentalBusiness/Misc/ConvertDatabases5.cs` | 1 | ’: 8810 |
| `OpenPmsDentalBusiness/TableTypes/Disease.cs` | 3 | ’: 52, 56, 58 |
| `OpenPmsDentalBusiness/TableTypes/RxPat.cs` | 1 | “: 40; ”: 40 |
| `OpenPmsDentalBusiness/TableTypes/SheetFieldDef.cs` | 3 | no-break space: 25, 26, 27 |
| `OpenPmsDentalBusiness/X12/X277.cs` | 11 | –: 445, 447, 449, 451, 453, 455, 457, 459, 461, 463, 465 |
| `RdlEngine/Definition/Axis.cs` | 1 | ’: 56 |
| `RdlEngine/Definition/DataElementOutput.cs` | 1 | ’: 37 |
| `RdlEngine/Definition/DataPoint.cs` | 1 | “: 47; ”: 47 |
| `RdlEngine/Definition/DataSetDefn.cs` | 1 | ’: 58 |
| `RdlEngine/Definition/DataSourceDefn.cs` | 2 | “: 45, 46; ”: 45, 46 |
| `RdlEngine/Definition/Filter.cs` | 2 | “: 77, 78; ”: 77, 78 |
| `RdlEngine/Definition/Grouping.cs` | 3 | ’: 74, 75; “: 81; ”: 81 |
| `RdlEngine/Definition/Matrix.cs` | 1 | “: 60; ”: 60 |
| `RdlEngine/Definition/ReportDefn.cs` | 2 | “: 82, 83; ”: 82, 83 |
| `RdlEngine/Definition/Style.cs` | 1 | “: 62; ”: 62 |
| `RdlEngine/Definition/Subreport.cs` | 2 | “: 38, 39; ”: 38, 39 |
| `RdlEngine/Definition/Subtotal.cs` | 1 | “: 51; ”: 51 |
| `RdlEngine/Definition/Table.cs` | 2 | “: 55, 58; ”: 55, 58 |
| `RdlEngine/Definition/ToggleImage.cs` | 2 | “: 38, 39; ”: 38, 39 |
| `UnitTests/UnitTests/ProceduresTests.cs` | 1 | no-break space: 1238 |
| `WpfControlsOD/Bridges/ClioSoft.cs` | 1 | “: 20; ”: 20 |
| `WpfControlsOD/Bridges/MediaDent.cs` | 1 | é: 79 |
| `WpfControlsOD/Bridges/Planmeca.cs` | 1 | ”: 19 |
| `WpfControlsOD/Bridges/Romexis.cs` | 1 | ”: 19 |
| `WpfControlsOD/Bridges/SOTACloud.cs` | 1 | é: 81 |

## Tests

- **Build**: the whole `OpenDental.Local.slnf`, Debug x64, MSBuild 18 with `-nodeReuse:false`: 0 errors, 2,810 warnings (none in a
  changed file's new text).
- **Full run** (`tools/run-tests.ps1 -Mode Full -Platform x64 -RequireBuildOutput`, submodules initialised): 134 suites, 12,876 tests,
  12,675 passed, 200 skipped, 1 failed. Among them M2ERATests 53/53 (reads `X835.cs`), ReportTests 49/49 (reads the report files),
  GoldenOutputTests 39/39 (the `.dsr` fixture untouched), UnitTests 1,729 passed and 3 skipped (the `.resx` and the seed dump), BERATests,
  M2CANTests, EhrTests, NoHqTests, ProjectFileTests, RdlCodeTests all green.
- **The one failure** is `ToothChartImageTests.ChartScenes_MatchTheWpfBaselines`: every WPF 3D scene rendered all black (258 scenes, the
  whole image), the desktop session's rendering, not this change (no tooth chart file is touched). Run again alone, the suite passed with
  that test skipped (no interactive desktop at that moment).
- **The check itself**: `tools/check_utf8.py --check` passes on the tree (13,989 text files, 1 allowed); in a scratch repository it failed
  on a Windows-1252 C# file, a UTF-16 file, a non-ASCII PowerShell script without a byte order mark, a `.resx` reference read as
  Windows-1252 and on stale allow-list entries, and `--convert` kept mixed CRLF and LF line ends. Every converted blob was checked against
  its base blob: the Windows-1252 decoding of the old equals the UTF-8 decoding of the new, with the same line ends and byte order mark
  state. `tools/Test-NoEolFlips.ps1`: 0 files changed their line ends. `tools/check_doc_links.py`: no broken link.

## Review

A wide but mechanical change: one person, the audit script's own report as the record (`--convert` refuses a file it cannot verify), no
separate review.
