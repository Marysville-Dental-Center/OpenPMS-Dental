# Move from Open Dental

Your Open Dental database becomes an Open PMS - Dental database: patients, appointments, charts, accounts, insurance and images stay. This
is called **adoption**. It runs once, on a copy, never on the live database, and the original stays untouched as your way back.

> **Not yet with this version.** The program works only with the practice's own OpenPMS API server, and the first version of that server ([OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service)) is for practices that begin with Open PMS. It can't take over an adopted database yet. Until its guide says so, stay with Open Dental. What can be
> done now is the list below and a rehearsal on a copy. The tool that adopts is in no release; it is [built from the source](../../tools/AdoptionValidation/README.md).

## Which Open Dental versions

| Open Dental version of your database | Can it be adopted? |
|---|---|
| 24.3.63 | Yes |
| 25.3.48 (also a 25.3.54 install whose database is labelled 25.3.47) | Yes |
| 26.2.x (Open Dental's current stable version) | Yes, when its schema equals Open Dental's published 26.2 schema exactly; adoption checks it first and names any difference |
| Any other version | No: update Open Dental to a version above first |

Your version is in Open Dental under Help > About, and in the `DataBaseVersion` preference.

## Look at these first

- **Windows accounts:** everybody signs in with one, so the practice needs a Windows domain of its own and an account for each person.
- **The OpenPMS API server:** the program works through the practice's own server. It is set up and tried before the day.
- **Patients who share an e-mail address:** in Open PMS each patient has a different one, or none. Families often share one: leave it with one member and take it off the others, in Open Dental, before the day
  ([runbook, step 0.2.1](../admin/adoption-runbook.md#0-preparation-the-week-before)).
- **A practice in Canada** can't move to this version.
- **Messages with other programs (HL7), or eClinicalWorks:** a practice that depends on them can't move to this version. The OpenPMS API will exchange them later ([design](../specs/api-hl7.md)).
- **User queries and report files of your own** are not in this program. The built-in reports are.
- **Programs that read the database themselves,** such as reporting tools or portals: list them. They go on when they are pointed at the new database. Ask the vendor whether the program can read through the OpenPMS API.

## Steps

For an office, follow the full procedure, [the adoption runbook](../admin/adoption-runbook.md): it has every command, what to expect, a second
person's checks and the rollback. In outline:

1. **The week before:** check the server and the database, rehearse on a copy, and list the settings to enter again
   ([runbook, preparation](../admin/adoption-runbook.md#0-preparation-the-week-before)).
2. **On the day:** stop and uninstall Open Dental on every workstation and its services
   ([step 2](../admin/adoption-runbook.md#2-stop-and-uninstall-the-open-dental-services-and-clients)).
3. **Back up, then copy** the database on the server ([step 3](../admin/adoption-runbook.md#3-back-up-and-copy)).
4. **Adopt the copy** with `AdoptionValidation adopt` ([step 4](../admin/adoption-runbook.md#4-adopt-the-copy-without-starting-the-program)).
   The program can't do it: it has no connection to a database any more.
5. **Validate**, connect the OpenPMS API server and link the first administrator, start the program, enter the stored passwords again, and switch every workstation
   ([steps 6 to 8](../admin/adoption-runbook.md#6-validate-the-adopted-copy-then-start-the-program)).
6. **Point your other programs** (reports, portals, imaging bridges) at the adopted database
   ([step 9](../admin/adoption-runbook.md#9-point-the-other-programs-at-the-adopted-database)), then go live.

After adoption, Open Dental can no longer open the copy. Going back means [the rollback](../admin/adoption-runbook.md#rollback): the untouched original.

## More

- What adoption changes, step by step: [Adopting a database](../develop/release-process.md#adopting-a-database).
- How Open PMS - Dental differs from Open Dental: [differences.md](../differences.md).
