# CLAIMS-MOVE-1: the setting Legacy Open Dental claims, the claims switch and Clearinghouses (program part, built)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 2, 3 and 5; the owner's decision:
[owner-questions.md](../decisions/owner-questions.md#claims-move-the-programs-other-claim-connections-stay-behind-the-setting-legacy-open-dental-claims-2026-12-16).
The API's part: OpenPMS-Dental-API-Service `docs/claims-move.md`; the specification OpenPMS-Dental-API `6631242`, `adece29`, `51b7a5a`
(the program's two settings in `forksetting`, which the API reads).

## Done

- **The settings** (`ClaimsLegacySetting`): `ClaimsLegacyProgram` (Legacy Open Dental claims; on unless the trimmed value is `0`, as the
  API reads it, so a missing, blank or stray value never means off) and `ClaimCreationTime` (`hh:mm:ss`, 19:00:00 when missing), rows of `forksetting`.
- **Fork step 2026121651** (`db/migrations/2026121651_claims_legacy_program.sql`): inserts `ClaimsLegacyProgram` = `0` when the row is
  missing, keeps a value already there, safe to run twice; `db/init/new-database.sql` regenerated with the row. The adoption row check
  allows that one row in the new `forksetting`; the 26.1 migration test leaves the step's line out of the steps that change nothing.
- **The switch** (`ApiClaims.IsClaimsAreaServed`): false with the setting on, without an API address or a sign-in, or while the API does not
  list the feature `ClaimsArea` and every operation of the area; true when it does; refused (`ApiAreaUnavailableException`) only when the
  API served the area in this sign-in and does not answer now. `ApiArea.Claims` is an area of `ApiRouting` (its step, feature and 26
  operations) but not of `AreasInThisBuild`. Nothing calls the switch yet but Clearinghouses: the writers are routed in the next pieces.
- **Clearinghouses:** a **Claims** group under the list (the list 62 px shorter, the window its size) on a computer with an API address:
  the setting and the time. Save checks the time and saves it (Setup permission, security log); a changed setting goes through
  `getClaimsOwner` / `setClaimsOwner` with its ETag, and a `409 claims_in_flight` is shown in the API's words with what is under way,
  keeping the old value; with an API that lists neither operation the program writes the row itself; with the API unreachable the change is
  refused. With the switch true at sign-in, only the OpenPMS API connection is listed, and Add and Automatic Report Settings are hidden.
- **The question pattern's transport:** a problem's `question` (code, text, at most 10 choices, bounded) is read into
  `ApiException.Question` (`ApiQuestion`), for the routed windows' prompts.
- **Tests:** `ForkMigrationTests.ClaimsLegacyProgramStepTests` (4: the step's file; a database without the row gets it at `0` and a second
  run changes nothing; a row there keeps its value; the new database holds it); `OpenPmsApiTests.ClaimsAreaSwitchTests` (11: the area's
  routing table, the switch's cases, the setting's reading, the time, the change through the API, the in-flight refusal, the program's own
  write); `UiRefreshTests.ClaimsMoveClearinghousesTests` (2: the group's place inside the window, the list with the API owning claims).
  Gallery G-CLAIMS-MOVE (Clearinghouses before, with the group, and with the API owning claims, 100% and 150%; `ClaimsMoveGallery`).

## Not done here

- The writers of the area (design, sections 4 and 6): the next pieces, from CLAIMS-MOVE-2 (estimates).
- The writers of the design's section 8, whose operations the specification gave in 45e710c.
