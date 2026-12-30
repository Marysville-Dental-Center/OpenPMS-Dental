# Move from Open Dental

Your Open Dental database becomes an Open PMS - Dental database: patients, appointments, charts, accounts, insurance and images stay. This
is called **adoption**. It runs once, on a copy, never on the live database, and the original stays untouched as your way back.

![The Adopt Database window on a restored copy of an Open Dental 25.3.48 database](../screenshots/howto-adopt-database.png)

## Which Open Dental versions

| Open Dental version of your database | Can it be adopted? |
|---|---|
| 24.3.63 | Yes |
| 25.3.48 (also a 25.3.54 install whose database is labelled 25.3.47) | Yes |
| 26.2.x (Open Dental's current stable version) | Yes, when its schema equals Open Dental's published 26.2 schema exactly; adoption checks it first and names any difference |
| Any other version | No: update Open Dental to a version above first |

Your version is in Open Dental under Help > About, and in the `DataBaseVersion` preference.

## Look at these first

- **Messages with other programs (HL7):** the setup installs no HL7 service, so messages with a medical record system or a laboratory stop. A practice that depends on them waits until the OpenPMS API exchanges them ([design](../specs/api-hl7.md)).
- **Patients who share an e-mail address:** in Open PMS each patient has a different one, or none. Families often share one: leave it with one member and take it off the others, in Open Dental, before the day
  ([runbook, step 0.2.1](../admin/adoption-runbook.md#0-preparation-the-week-before)).
- **Programs that read the database themselves,** such as reporting tools or portals: list them now. They go on after the move, when they are pointed at the new database.

> **Planned:** with the next large release, more of a practice's day changes. Everybody signs in with a Windows account, so the practice needs a Windows domain and [a linked account for each person](link-users-to-windows-accounts.md).
> User Query and report files of your own end. And the program works through the practice's own OpenPMS API server; other programs that read the database have to be changed in the end. Count on it before you move.

## Steps

For an office, follow the full procedure, [the adoption runbook](../admin/adoption-runbook.md): it has every command, what to expect, a second
person's checks and the rollback. In outline:

1. **The week before:** check the server and the database, rehearse on a copy, and list the settings to enter again
   ([runbook, preparation](../admin/adoption-runbook.md#0-preparation-the-week-before)).
2. **On the day:** stop and uninstall Open Dental on every workstation and its services
   ([step 2](../admin/adoption-runbook.md#2-stop-and-uninstall-the-open-dental-services-and-clients)).
3. **Back up, then copy** the database on the server ([step 3](../admin/adoption-runbook.md#3-back-up-and-copy)).
4. **Adopt the copy** with `AdoptionValidation adopt` ([step 4](../admin/adoption-runbook.md#4-adopt-the-copy-without-starting-the-program)).
   A small office without the tools can use the program's **Adopt Database** window instead (above): it opens at the program's start on an
   Open Dental database of a version above. Tick that it is a restored copy, type the database name, and click **Adopt**.
5. **Validate**, start the program, enter the stored passwords again, and switch every workstation
   ([steps 6 to 8](../admin/adoption-runbook.md#6-validate-the-adopted-copy-then-start-the-program)).
6. **Point your other programs** (reports, portals, imaging bridges) at the adopted database
   ([step 9](../admin/adoption-runbook.md#9-point-the-other-programs-at-the-adopted-database)), then go live.

After adoption, Open Dental can no longer open the copy. Going back means [the rollback](../admin/adoption-runbook.md#rollback): the untouched original.

## More

- What adoption changes, step by step: [Adopting a database](../develop/release-process.md#adopting-a-database).
- How Open PMS - Dental differs from Open Dental: [differences.md](../differences.md).
