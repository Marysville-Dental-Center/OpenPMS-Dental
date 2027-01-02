# READS-L1: the lists in memory, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Piece L1 of the groundwork for [reading through the OpenPMS API](../specs/api-reads.md#33-the-lists-in-memory), under [READS-L2 and L4](READS-L2-L4.md). **Switched off:** the area `ReferenceData` is not in
`ApiRouting.AreasReadInThisBuild`; the lists come from the database as before.

## What it is

| | |
|---|---|
| `Api/ReferenceData.cs` | `getReferenceData`: one call for any number of lists with the versions held, the answer checked as a whole, a list as the program's rows, the rows into the caches |
| `Api/Generated/ApiReferenceLists.g.cs` | 119 of the 121 lists, written by the generator from the specification (`x-lists`): the class of the rows, their order, the events, what depends on the user, which rows and columns are left out |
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
Two tests hold the code to this: `LeftOutReadersTests` finds every class of the compiled program that reads such a column and holds it to `tests/OpenPmsApiTests/left-out-readers.tsv`, which says of each how it gets the value and which nobody has looked at yet (none is left), and `LeftOutPreferenceTests` does it for the preferences. Both lists only get shorter where a reader would stop.

| Column | Read by | It then comes from |
|---|---|---|
| `Clearinghouse.CommBridge` | everywhere: the cache itself (which clearinghouses are hidden), the default clearinghouse, Edit Claim, Insurance Plan, the Account's tool bar, the threads of the main window, all sending | **the list,** with the words of `listClearinghouses`. Null is a stored number that the API does not know: in the program an unknown one too, never None |
| `Userod.UserNumCEMT`, `UserGroup.UserGroupNumCEMT` (nobody since the [Central Manager](../specs/central-manager-removal.md) is gone) | every list of users or groups to choose from (`Userods.GetUsers`, `UserGroups.GetList`), adjustment types a group may not use | **the list says yes or no for each row:** `IsFromCentralManager`, which a row of the database answers by its number. These readers only ask whether it is 0; the number itself is read only where the Central Manager writes to a practice's database, from the database |
| `Clearinghouse.LoginID`, `Password`, `ClientProgram`, `EnableXConnect`, `ModemPort`, `SenderTIN`, `ISA02`, `ISA04` | Legacy Open Dental claims (sending, reports, eligibility), Edit Clearinghouse | the operations of claims sending, which give the sign-in and the finished texts, the sender in them: the clearinghouse in memory is asked for none of these (also not before a batch goes out). The setup window: own operation |
| `Provider.SSN`, `MedicaidID`, `StateLicense` | printed and electronic claims, eligibility, sheets with the provider's numbers, statements, lab orders and their import, lab cases | the operations of claims, statements and sheets, which answer with the numbers to print. A lab case for Glidewell takes the default license of `listProviderClinics` |
| `Provider.HourlyProdGoalAmt` | the production goal of the day in the appointment book | the days of the schedule, which come with the goal |
| `Provider.Birthdate`, `DEANum`, `StateRxID`, `StateWhereLicensed`, `GlidewellAcctNum` | Edit Provider and its clinics, electronic prescriptions, the lab bridge | own operation. The numbers of a clinic and the defaults are in `listProviderClinics` too, and electronic prescriptions take them from there |
| `Provider.EcwID` | the bridge to eClinicalWorks (HL7) | the API makes the messages; until it does, the start does not go on for a practice with eClinicalWorks |
| `Clinic.BankNumber`, `Account.BankNumber`, `PracticeBankNumber` | deposit slips, the Swiss payment slip on a statement, Edit Clinic, Practice, Edit Account, Pick Account, typed notes in the background | a new deposit: `getNewDepositEdit`; Practice and the Swiss payment slip: `listPreferences` (`PreferenceReads`); the other setup windows: own operation. What is typed into a deposit or an accounting entry is masked with the numbers that are there, and none is asked for. The practice as the clinic "Unassigned" (`Clinics.GetPracticeAsClinicZero`), which the lists of clinics show, is without it like every clinic |
| `Clinic.MedLabAccountNum` | Edit Clinic, Medical Labs | Edit Clinic: own operation. Medical Labs: `listMedLabOrders` names the clinic of each order |
| `Employee.PayrollID`, `EmailPersonal`, `WirelessPhone` | the time card export, Select and Edit Employee, the setup wizard | own operation |
| `Employer.Address` to `Phone` | the import of an 834 file, a referral made from an employer, the text of an employer | `listEmployers` for the employers that are meant: once for each name in an 834 file, once for Trojan's report |
| `Referral.SSN` | Edit Referral, the merge of referrals | own operation |
| `Userod.Password`, `DomainUser`, `BadgeId`, `FailedAttempts`, `DateTFail`, `IsPasswordResetRequired`, `PasswordIsStrong`, `DateTLastLogin` | the sign-in, Edit User, badges | the sign-in ([section 8](../specs/api-reads.md#8-signing-in)): with Windows accounts only nobody has a password, and the API says whose account or badge it is; the setup windows: own operation |
| `EmailAddress.EmailPassword`, `AccessToken`, `RefreshToken` | sending and receiving e-mail from this computer | the API sends and receives |
| `Ebill.ElectUserName`, `ElectPassword` | electronic statements and their setup | the operations of statements; the setup window: own operation |
| `ProcMultiVisit.PatNum` | the claims of a group of visits | the save, which the API does |
| `ProviderErx.AccountId`, `UserId`, `IsSentToHq`, `PatNum` | electronic prescriptions (NewCrop) | not asked: which providers are enabled comes with the list. The account and its patient only a distributor's own database has |
| `HL7Def.SftpPassword` | Edit HL7 Definition, the service that moves the files | own operation |
| `ChartView.OrionStatusFlags`, `PatFieldDef.PickList` | the log line of a changed chart view; the old pick lists | not needed: no longer used |
| `ProgramProperty.PropertyValue` of a credential | the bridges and their setup windows | [the conditions below](#credentials-of-program-links-the-conditions-for-switching-on) |
| `NewCropPassword` | `NewCropConfig.ImportLegacyPrefs`: once, while the preference `NewCropName` is set and the program link has no account yet, it copies the old preferences into the link | **open:** nothing answers with it yet, and the copying would stop here |
| `ArchivePassHash`, `ArchiveKey` | Backup and the archive | the API's archive job |
| `ReadOnlyServerMySqlPassHash`, `ReportingServerMySqlPassHash` | Server Connections, Report Setup, the connection itself | gone with the program's access to the database |
| `TerminalClosePassword` | closing the kiosk (Patient Terminal) | an operation that compares; the value never comes |
| `RegistrationKey`, `UpdateStreamLinePassword`, `VoiceMailSMB2Password`, `CentralManager*` | the trial version, enterprise setup, the Central Manager | own operation where a window shows them |
| `DistributorKey` | the schedule, repeating charges | the list, as `1` or `0` only: the API never sends what is stored, as an older database may hold an old text there. Neither `listPreferences` nor `savePreferences` has it |
| `DxcPartnerClient`, `DxcPartnerServiceID` | Edit Clearinghouse, eligibility and claims through ClaimConnect | claims sending; the window says that they are not shown, and sends one only when it was typed |

A preference that only the jobs of the API write (the last day of aging, for example) is in a list of its own, `PrefsOfJobs`, and has its value. For the other preferences left out, `LeftOutPreferenceTests` holds the code to this table: a new place that reads one fails it.

## Credentials of program links: the conditions for switching on

The list of program link settings says that a credential is stored, never what it is. Windows and buttons that only ask whether one is entered work with that (Payment and Insurance Payment too, whether X-Charge is offered). The general window of a link, QuickBooks Online, Postcards, USPS, Clerri and Global Payments V2 show that one is saved, and save nothing of it when it was not typed anew. Whatever needs the credential itself stops with the setting's name. The list is not switched on before each row below has what its last column names, and nothing in it is missing. An own window or call that isn't here needs no credential.

**Whose call it is** (owner, 2026-12-28): the server makes every call to such a service itself, but for those that only this computer can make: to a card terminal, a card form for a typed number, or another program that is installed here. For these the program asks the
server for the credentials with `showProgramLinkCredentials`: for each call anew, on another thread than the window's, used for that call and kept nowhere, not in memory, a file, a log or a message (`ProgramLinkCredentialCalls`). These links have any:

| Link | With | Who may |
|---|---|---|
| X-Charge, EdgeExpress's terminal, PaySimple's typed number | the card transaction that was started (`startCardTransaction`) | who may start it |
| X-Charge, for a saved card | the card | `AccountModule` to change or remove it; `Setup` for the check in Database Maintenance |
| PreXion, Dental Studio, Clerri | nothing | whoever may click the link's button: the right is the button's, not one of its own |
| DemandForce (the practice's license key, as `ApiKey`; owner, 2026-12-30) | nothing | the same. A server from before says that it has none (409 `by_server`), and staff read that it has to be updated first |

Each answer is a line in the Audit Trail. When it is refused, the user reads why and the other program is not started. PreXion, Dental Studio, Clerri and the X-Charge Token Tool ask in this way (`ProgramLinkCredentialsL`, `FormXchargeTokenTool`) as soon as the list
doesn't tell the credential, so there is no switch of its own. Clerri asks only when the address of its dashboard has `[ClientKey]`. The card windows ask just after the start of a transaction that this computer sends (`CardLogins`), and Edit Credit Card for each card.

No computer gets the password of the SFTP server for images: files go through the API, and Data Paths says only that one is saved.

**The other links.** The last column names the server's operation, or says that there is no operation yet. "Program" is work here, with operations that exist.

**The rule for switching on:** the program links are read through the API only once each of these calls is served, or the owner has decided otherwise: a workstation gets no credentials for them, so their windows would stop with the setting's name. The server's own switches for these calls have to be on by then, too: while one is off (409 `not_by_server`), the program makes the call itself, which it can only with the stored credentials. The program asks for both, so that nothing is found out at the first sale (`CardCompanyCheck`):

- **The server's version:** the lists are not read through a server that doesn't list the card features (`ApiRouting.GetReadFeatures`): `CardCallsByServer`, `CardWaitsByServer` and `SignedByServer` on `/cardtransactions`, `RemovedAtProcessor` and `ChangedAtProcessor` on `/creditcards`.
- **The practice:** for each card company whose program link is enabled, the server says that the practice has switched it over: one more feature on `/cardtransactions`, `CardCallsByServer.` with the name of the source (`XWeb`, `EdgeExpressCNP`, `PayConnect`, `PaySimple`, `MeetInTheCloudTerminal`). `GetReasonNotToPublish` names the companies that aren't, in words for staff. No server lists these five yet: until one does, the check says no.
- **X-Charge alone** needs nothing of this: its program on this computer gets its login for each start.

| Stops when the list is switched on | Credential | What it does with it | At the server |
|---|---|---|---|
| X-Charge setup, EdgeExpress setup | `Password`, `AuthKey` | fills its boxes; clinics that have the practice's follow a change; the check that a clinic is complete | `getProgramWhole` (`IsSet`, `IsSameAsPractice`). Program: "saved" in place of the value |
| X-Charge at the desk: Payment, Insurance Payment, Edit Credit Card, Manage Credit Cards, recurring charges run from the window | `Password` | starts the X-Charge program with it | `showProgramLinkCredentials`, with the card transaction or the saved card |
| EdgeExpress's terminal | `AuthKey` | every request | `showProgramLinkCredentials`, with the card transaction. A saved card is changed and removed by the server |
| X-Web | `AuthKey` | every request | `startCardTransaction` and `runCardTransaction` for a void and a refund; `updateCreditCard` and `deleteCreditCard` with `AtProcessor`. The program makes no sale with it and saves no card |
| EdgeExpress's web page | `AuthKey` | every request | `runCardTransaction` with `CanWait` for all its card transactions and for saving a card; `updateCreditCard` and `deleteCreditCard` with `AtProcessor` |
| PayConnect setup | `API Key`, `API Secret` | fills its boxes; the check that a clinic with a Secret has a payment type; Test connection | `getProgramWhole`, `testSystemProgramLink`. Program: "saved" in place of the value |
| PayConnect at the desk, its payment form and its terminals | `API Key`, `API Secret` | every request | `runCardTransaction`, at a terminal and on its page with `CanWait`, also for saving a card. Nobody asks PayConnect when a card is removed |
| PaySimple setup | `PaySimple API Key` | fills its box; clinics follow the practice; Test connection | `getProgramWhole`, `testSystemProgramLink`. Program: "saved" in place of the value |
| PaySimple at the desk | `PaySimple API Key` | every request | a typed number: `showProgramLinkCredentials`; a void, a refund and a sale on a saved card or bank account: `runCardTransaction`; removing one: `deleteCreditCard` with `AtProcessor` |
| Global Payments V2 at the desk, and the test in its setup | `AppKey` | every request | `runCardTransaction`, at a terminal with `CanWait`, also for saving a card; the test: `testSystemProgramLink`. Nobody asks Global Payments V2 when a card is removed |
| eRx setup | DoseSpot subscription and clinic keys, NewCrop password | fills its boxes; tests a clinic | `testErxClinic`. Program: "saved" in place of the value |
| eRx: the prescribing page, its notices, the medication history | the same | signs the user in at the service | `openErxPage` and `refreshErx` for DoseSpot, `showErxCredentials` for NewCrop |
| Transworld setup, and its placements | `SftpPassword` | compares it to write the log line; a clinic's first own settings copy it; the transfer | `saveProgramLink` logs the change, `testSystemProgramLink`, `sendTransworldPlacements`. Program: the setup |
| Data Paths; images on an SFTP server, and the check of it at start | `FTP Password` | fills its box; the connection | the files' own operations. Program: "saved" in place of the value |
| QuickBooks Online | `Client Secret`, `Refresh Token`, `Realm ID` | every request; the next refresh token is stored with `rotateProgramLinkSecret` | connecting, disconnecting, the lists, sending a deposit and what became of it: [the design](../specs/api-quickbooks-online.md) |
| Postcards (PostcardMania) | `API Key`, `API Secret` | every request | `getPostcards`, `testPostcardAccount`, `listPostcardDesigns`, `openPostcardDesign`, `checkPostcardRecipients`, `getPostcardCheck`, `estimatePostcards`, `orderPostcards`, `listPostcardOrders`, `cancelPostcardOrder`, `resolvePostcardOrder`. A proof's picture needs no credential: the program loads it from the vendor's address |
| USPS: the check of an address, the test | `Consumer Secret` | every request | `checkPostalAddress`, `testPostalAddressCheck` |
| PDMP: the report of a patient, the check of the setup | passwords, client key, the client certificate and its password | every request | `requestPdmpReport`, `openPdmpReport` (each writes its record itself), `testPdmpSetup`, `importPdmpCertificate`. A client certificate that is kept in a computer's own store can't be used by the server: it has to be imported into the link, and the setup window says so |
| XVWeb | password | signs in at the viewer | `getProgramLinkToken`. Program: the bridge |
| Recall postcards through Divvy | `API Key`, `Password` | the request that sends them | none needed: the connection stays in the program (owner, 2026-11-08) and is still to be rebuilt; the button says so |
| DentalTek: a click on a telephone number | `Enter your API Token` | the request that dials | `callPhoneNumber`. This computer dials only when no token is stored (the request has the name of the Windows user) and with "premise" (the vendor's program on this computer gives the token) |
| DemandForce | `Enter your DemandForce license key (required)` | goes into the file that the program on this computer takes over | `showProgramLinkCredentials` |
| Pearl: an image is sent and its findings are fetched | `Client Secret` | the sign-in, once in some days | `getProgramLinkToken` (owner, 2026-12-30): the server signs in, and this computer gets the token alone. It is in memory only, until an hour before its end, and serves every image. When Pearl refuses it, another one is asked for once (`WasRefused`) and the call is made again. For `ImagingModule` or `ImageCreate` |
| Text messages through CallFire | `Key From CallFire` | every message | none needed: the connection is still to be rebuilt (owner, 2026-11-08), and the window says that nothing was sent |
| E-mail through Google | `Client Secret` | the sign-in of an address, and each connection | `startEmailAddressSignIn`, `completeEmailAddressSignIn`; sending and receiving are the API's. Program: the sign-in's window |
| Recurring charges and the credentials of the API's own calls | those of the four processors | the setup windows send a changed credential to the API's key store too | `setSystemProgramLinkCredentials`. The first copy is made before the list is switched on: afterwards the program has nothing to copy. One that can't be told here is never sent, neither as unchanged nor as empty: the window names it (`BillingCredentials.GetNotKnown`) |

**What the program does when the server makes these calls.** Where the server doesn't make them (409 `not_by_server`), the program goes on as before:
- **A patient's prescription monitoring report** is asked for once and never repeated by the program (`PdmpCalls`, `ApiOperation.IsNeverRepeated`), with 60 seconds of time and no button to stop it, since each question stays on the state's record. After a lost answer the window says: "No answer came. The state's service may have been asked already, and each question is kept on its record. Ask again only if you need the report."
- **A click on a telephone number** (DentalTek; `PhoneCallCalls`, `PhoneCallL`) is one request to the server, never repeated by the program, and the window goes on at once. A second click on the same number while it is being dialled does nothing. The user reads only what went wrong:
  - DentalTek refused, or wasn't asked: "Unable to place phone call.", with the server's reason.
  - No clear answer: "No clear answer came, so a phone may have rung already. Dial again only if none did."
  - 409 `dialed_by_windows_user` and `dialed_with_local_token`: this computer dials, as without the API.
- **A client certificate of this computer's own store:** the program exports the chosen one with its key in memory and hands it to the server, without a file. Where the key can't be exported, the window says: "The key of this certificate can't be exported from this computer. Ask your vendor for a new one, or have IT export it as a .pfx file, and import that here."
- **The certificate's line in the setup** (whose it is, who issued it, until when, or why it can't be used) comes from `getProgramWhole` (`ClientCertificates`), beside the window; when that doesn't answer, the line says what this computer knows.
- **A postcard mailing** (`PostcardCalls`, `PostcardMailing`) names the patients by number; the server counts the cards, makes them from what is stored, and writes the lines of the audit trail. One of more than 50,000 patients is split by the window, one estimate and one order for each part and one question with the sum; with one card per household, a household is in one part. It stops at a part whose outcome isn't known.
  - An estimate buys once. After a lost answer the same button sends the same order again, and the server says what became of it. When a name, an address or the day changed since the estimate, nothing is ordered and the price is asked for anew.
  - An order whose outcome isn't known stands first under Recent Orders, as "Not known". **Settle...** (in place of **Cancel order** while it is selected) has the server look once more, then asks a person: it isn't there, or send it again under the same reference.
  - **Check addresses** lists every patient of a household with such an address, not only the guarantor.
  - **Setup** tests an account with what was typed and the stored rest. The API key may be left out of the list as the secret is; the window then says that both are saved, and keeps what isn't typed.

**The X-Charge Token Tool** (Database Maintenance) differs from the program without the API: it has no column for the token, which is for the question to X-Charge only; each look at one is a line in the Audit Trail (`listCreditCardsStoredAtXCharge`, `showCreditCardXChargeToken`). Both ways: a
check that stops says so, and no longer shows as invalid the cards that it did not reach.

**In the trial** (`tests/ApiTrialTests/Reads/ProgramLinkReads.cs`) the reads say whether a credential or token is there and is the stored one, never what it is. A build of the service that doesn't list `showProgramLinkCredentials` is said as "NOT SERVED". Its line in the
Audit Trail is under `Setup`: "Program link credentials read: PreXionViewer, for the practice.", or for the clinic by its name.

**A credential whose row is not marked isn't told either.** The service goes by the setting's name, too: "password", "secret", "api key", "api token", "license key" and others. So are hidden those of CallFire, DemandForce, DentalTek, Dropbox, Pearl and Podium, Divvy's `API Key`, PayConnect's `Patient Portal Payments Token`, the `AuthKey` of X-Charge, the `API Secret` of PayConnect and the key of PaySimple before their windows marked them, and any value that is stored encrypted. `UntoldPropertyReadersTests` has the same words. **The answer has to mark such a row** (`IsMasked`), as the specification says from the next version of the server on: until then the program takes the list as damaged and refuses it as a whole.

Marked passwords of UAppoint, AvaTax and TrojanExpressCollect, and the old one of PayConnect, are read by nothing. That any signed-in user's program reads them is as it was with the database.

## Tests

`ReferenceDataTests` in `tests/OpenPmsApiTests`, against `FakeReferenceDataApi` through the real transport, without a database. `ListsInMemoryTests` and `ReferenceDataFollowerTests` run on with the real reader's rules.
