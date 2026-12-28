# READS-L1: the lists in memory, read through the API

Piece L1 of the groundwork for [reading through the OpenPMS API](../specs/api-reads.md#33-the-lists-in-memory), under [READS-L2 and L4](READS-L2-L4.md). **Switched off:** the area `ReferenceData` is not in
`ApiRouting.AreasReadInThisBuild`; the lists come from the database as before.

## What it is

| | |
|---|---|
| `Api/ReferenceData.cs` | `getReferenceData`: one call for any number of lists with the versions held, the answer checked as a whole, a list as the program's rows, the rows into the caches |
| `Api/Generated/ApiReferenceLists.g.cs` | 117 of the 119 lists, written by the generator from the specification (`x-lists`): the class of the rows, their order, the events, what depends on the user, which rows and columns are left out |
| `tools/api-client/lists.txt` | only the columns of a class that the specification does not serve at all, each with its reason; what the API says of a row in place of a column; and the lists that are not taken: the slots of the mounts' layouts (`MountItemDefs`, `MountItemDefGuides`), which no cache of the program holds |
| `CacheAbs.PrepareRows` | what a class adds to its rows by itself, from other lists in memory and never from the database (the items of a claim form, the order of providers and clinics, `Operatory.IsInHQView`) |
| `CrudFramework/TableColumns.cs` | the columns of a class for code that finds them by reflection |

- **One call for the start**, whatever the number of lists: counted by a test. The query with every list's version is about 7.5 KB.
- **Each cache filled from the API equals the one filled by the class's own reader,** column by column, for every list, and equals what was sent.
- **A list that holds something of another** (claim forms, providers, clinics, operatories) is made again when only that other one changed.
- **An answer that is not right fills nothing:** a list missing or twice, no version, a column missing, a value of another kind. A list that only a newer server knows is passed over.
- **An operatory's links to the definitions of online scheduling** are not read with the list. They are null, which each save takes as "leave them as they are"; nothing else reads them.

## A column that a list leaves out

The API leaves credentials, some fields about staff, and fields that only a few windows need out of the lists. In memory such a column is **not known**, and reading it stops with `ColumnNotKnownException`, which names the class and the column ("Provider.SSN is not known here"). It is never an empty value: that would be shown, compared, or saved over the real one.

- 91 columns are properties now, over a private field (`TableBase.GetIfKnown`, `[ColumnField]`). A test fails when the specification leaves out a column that is still a plain field.
- **What is set afterwards is known.** A copy (`Copy()`) does not know it either. A save sends only what changed and does not compare what is not known (`ApiLeftOut`).
- **Next to no cost for rows of the database:** one comparison with null for each read, 7 billionths of a second in a debug build (12 against 5 for a plain field); copying a row is as before. Rows made by the program itself (`new Provider()`) know all their columns.
- **An error that is caught is not lost:** the first time somebody reads such a column, the log says who ("Provider.SSN < X12Sender.Write < ..."). Three places that turned every error into an empty value let this one through.

**Preferences and program settings** (`Pref.ValueString`, `ForkSetting.SettingValue`, `ProgramProperty.PropertyValue`):

- A preference that the list leaves out (`WithoutRows`) is in memory without its value. Reading it says "not known here"; `PrefC.ContainsKey` is true. Only a name that no list has is "an invalid pref name".
- `Prefs.IsValueKnown` asks without an error. Code that goes through all preferences skips those not known; a save compares and sends none of them, and what a user types is sent without an old value.
- A program link's setting is without its value only where its row says `IsMasked` or `IsHighSecurity` ([api-rows.md](../specs/api-rows.md), section 3). The bridges tell "entered or not told" from "empty", so no button vanishes and no setup is called incomplete because of it; the link's general
  setup window shows asterisks, and Save without typing leaves the value as it is.
- Nothing at the start needs one of them.

## Who reads a left-out column today

Found by the compiler (each such property marked for one build), 2026-12-27. Before the lists are switched on, each of these gets it as the last column says. "Own operation": the window asks the resource's own operation for the whole record when it opens. Code that only writes the column, and the Central Manager with its own database, is not listed.

| Column | Read by | It then comes from |
|---|---|---|
| `Clearinghouse.CommBridge` | everywhere: the cache itself (which clearinghouses are hidden), the default clearinghouse, Edit Claim, Insurance Plan, the Account's tool bar, the threads of the main window, all sending | **the list,** with the words of `listClearinghouses`. Null is a stored number that the API does not know: in the program an unknown one too, never None |
| `Userod.UserNumCEMT`, `UserGroup.UserGroupNumCEMT` | every list of users or groups to choose from (`Userods.GetUsers`, `UserGroups.GetList`), adjustment types a group may not use | **the list says yes or no for each row:** `IsFromCentralManager`, which a row of the database answers by its number. These readers only ask whether it is 0; the number itself is read only where the Central Manager writes to a practice's database, from the database |
| `Clearinghouse.LoginID`, `Password`, `ClientProgram`, `EnableXConnect`, `ModemPort`, `SenderTIN`, `ISA02`, `ISA04` | Legacy Open Dental claims (sending, reports, eligibility), Edit Clearinghouse | the operations of claims sending; the setup window: own operation |
| `Provider.SSN`, `MedicaidID`, `StateLicense` | printed and electronic claims, eligibility, sheets with the provider's numbers, statements, lab orders and their import, lab cases | the operations of claims, statements and sheets, which answer with the numbers to print |
| `Provider.HourlyProdGoalAmt` | the production goal of the day in the appointment book | the day of the schedule |
| `Provider.Birthdate`, `DEANum`, `StateRxID`, `StateWhereLicensed`, `GlidewellAcctNum` | Edit Provider and its clinics, electronic prescriptions, the lab bridge | own operation |
| `Provider.EcwID` | the bridge to eClinicalWorks (HL7) | the operations of HL7 messages |
| `Clinic.BankNumber`, `Account.BankNumber`, `PracticeBankNumber` | deposit slips, Edit Clinic, Practice, Edit Account, Pick Account, typed notes in the background | the operations of deposits; the setup windows: own operation |
| `Clinic.MedLabAccountNum` | Edit Clinic, Medical Labs | own operation |
| `Employee.PayrollID`, `EmailPersonal`, `WirelessPhone` | the time card export, Select and Edit Employee, the setup wizard | own operation |
| `Employer.Address` to `Phone` | the import of an 834 file, a referral made from an employer, the text of an employer | own operation |
| `Referral.SSN` | Edit Referral, the merge of referrals | own operation |
| `Userod.Password`, `DomainUser`, `BadgeId`, `FailedAttempts`, `DateTFail`, `IsPasswordResetRequired`, `PasswordIsStrong`, `DateTLastLogin` | the sign-in, Edit User, badges | the sign-in ([section 8](../specs/api-reads.md#8-signing-in)); the setup windows: own operation |
| `EmailAddress.EmailPassword`, `AccessToken`, `RefreshToken` | sending and receiving e-mail from this computer | the API sends and receives |
| `Ebill.ElectUserName`, `ElectPassword` | electronic statements and their setup | the operations of statements; the setup window: own operation |
| `ElectID.CommBridge`, `Attributes` | Electronic IDs, the payer lists of a connection, the check of claims to EDS | own operation; claims sending |
| `ProcMultiVisit.PatNum` | the claims of a group of visits | the save, which the API does |
| `ProviderErx.AccountId`, `UserId`, `IsSentToHq`, `PatNum` | electronic prescriptions (NewCrop) | their own operation |
| `HL7Def.SftpPassword` | Edit HL7 Definition, the service that moves the files | own operation |
| `ChartView.OrionStatusFlags`, `PatFieldDef.PickList` | the log line of a changed chart view; the old pick lists | not needed: no longer used |
| `WikiPage`: all but the title and the content of the master page | the wiki | the wiki's own operations |
| `ProgramProperty.PropertyValue` of a credential | the bridges and their setup windows | the operation that starts the bridge or makes its call; the setup window shows that one is stored. The general window of a link, QuickBooks Online, Postcards, USPS, Clerri and Global Payments V2 show it already; their tests of the connection need the operation. X-Charge, EdgeExpress, PayConnect, PaySimple and eRx fill their boxes with the credential, and stop with the setting's name until they have it |
| `ArchivePassHash`, `ArchiveKey` | Backup and the archive | the API's archive job |
| `ReadOnlyServerMySqlPassHash`, `ReportingServerMySqlPassHash` | Server Connections, Report Setup, the connection itself | gone with the program's access to the database |
| `TerminalClosePassword` | closing the kiosk (Patient Terminal) | an operation that compares; the value never comes |
| `RegistrationKey`, `UpdateStreamLinePassword`, `VoiceMailSMB2Password`, `CentralManager*` | the trial version, enterprise setup, the Central Manager | own operation where a window shows them |
| `DistributorKey` | the schedule, repeating charges | the list, as `1` or `0` only: the API never sends what is stored, as an older database may hold an old text there. Neither `listPreferences` nor `savePreferences` has it |
| `DxcPartnerClient`, `DxcPartnerServiceID` | Edit Clearinghouse, eligibility and claims through ClaimConnect | claims sending |

## Tests

`ReferenceDataTests` in `tests/OpenPmsApiTests`, against `FakeReferenceDataApi` through the real transport, without a database. `ListsInMemoryTests` and `ReferenceDataFollowerTests` run on with the real reader's rules.
