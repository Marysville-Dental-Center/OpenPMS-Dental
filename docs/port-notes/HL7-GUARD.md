# HL7-GUARD: HL7 messages stop where the OpenPMS API saves the records

Step 1 of [api-hl7.md](../specs/api-hl7.md#5-steps) (owner, 2026-12-23: practices with HL7 stay on the version before; all others go ahead). It acts once an area that the messages write is in
`ApiRouting.AreasInThisBuild`, as since version 1.0; before that nothing was read, asked or refused. The one place that decides is `Hl7InterfaceGuard` (`OpenPmsDentalBusiness/Api`).

| Where | With such an area in the build |
|---|---|
| The HL7 service (`ServiceHL7.StartManually`) | Says why in the Windows log and stops, before the database, the folders and the connections. Also once the API exchanges the messages: there must be one receiver |
| The readers (`MessageParser.Process`, `EcwADT`, `EcwSIU`) | Stop before the first row, not even `hl7msg`. They had `KeepDirect`, which wrote beside the API |
| HL7 Defs, Enabled; eClinicalWorks, Enabled, without a definition | Refused with the reason, in the window (`Hl7InterfaceL`), until the API lists the feature |
| An update (`PrefL.CheckHl7Exchange`) | Stops with the reason and exit code 178: beside the question about shared e-mail addresses, before the backup and the first step, and again before the release is published. The second time the database has its steps already, so the text sends nobody back to the version before: once the reason is gone the program is started again, or the backup made before the update is put back. Without a database it is asked after the sign-in, when the lists say what is enabled, and before the release is published (`StartWithoutDatabase.GetProblemOfPractice`) |

- **An adoption of an Open Dental database** (`Adoption.Preflight`) asks the same before it changes the copy, a medical lab's definition and eClinicalWorks included, and doesn't begin. One that was begun can only be finished.
- **Canada is asked at the same places, before HL7** (exit code 181): the OpenPMS API does not know Canada's rules for claims yet ([legacy-claims-sending.md](../specs/legacy-claims-sending.md#11-the-owners-answers-2026-12-22)).
- **Which area stops which messages** is `GetWriters`, which names every `ApiArea`, so a new area must be decided. Setup lists, patients, appointments and procedures stop both the definitions' and the older eClinicalWorks messages; the
  chart's clinical records the definitions' only. Lab results write none of today's areas; the labs' tables and the images are to be added there when they become areas.
- **Three features** on `/hl7msgs`: `Hl7Interface`, `Hl7EcwOlder`, `Hl7MedLab`, since the API serves them one after another.
- **Before anyone is signed in** the update asks `getCapabilities` with the computer's certificate alone. Today's API refuses that (401), which counts as "not listed". No answer stops the update too.
- **For the service's side:** `getCapabilities` must answer without a sign-in before a feature is listed, or an update with HL7 never goes on; and the API's deploy, which can apply the database steps first, must ask the same question.

Tests: `AdoptionSharedEmailDbTests` (ForkMigrationTests: an adoption that doesn't begin), `Hl7InterfaceGuardTests` (OpenPmsApiTests), `Hl7GuardTests` (ODOPTSTests: the setup read from a database, an update with one more step, the two windows).
