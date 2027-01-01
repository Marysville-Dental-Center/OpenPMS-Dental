# PUBLIC-INSTALL: the setup's question, three scripts, one switch

Design: [public-install.md](../specs/public-install.md). None of it is Open Dental's.

| What | Where |
|---|---|
| The question before a file is changed | `installer/OpenPmsDental.iss` (`ReplaceProblem`, `NextButtonClick`, `PrepareToInstall`, `NeededSchemaLevel`); `OpenPmsDentalDbSettings/ReplaceCheck.cs`; `ApiConnectionTest.AskProgramStatus` |
| `/check-start` | `OpenPmsDentalBusiness/Api/StartCheck.cs`; `ProgramEntry.Main`, before the first window |
| The scripts | `tools/WindowsAccount`, `tools/workstation` |

- **With each new database step** `NeededSchemaLevel` in the setup script becomes that step's level. `InstallerTests` is red until then.
- `ExtractTemporaryFiles('{app}\*')` unpacks into `{tmp}\{app}`: Inno Setup keeps the constant's name (tried with version 6).
- The setup asks once: on the way from its last page, or, where that page isn't shown, in `PrepareToInstall`. Going back and changing a value asks again.
- **Not Windows' own `curl.exe`,** which a first form used: with TLS 1.3 it can't use a certificate file whose key Windows keeps the old way (seen: `SEC_E_INTERNAL_ERROR`), and it can't check what the program checks.
