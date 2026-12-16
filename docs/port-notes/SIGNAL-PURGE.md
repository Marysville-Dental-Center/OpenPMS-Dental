# SIGNAL-PURGE: the weekly signal purge runs in the OpenPMS API (program part, built)

The design: [signal-purge-api.md](../specs/signal-purge-api.md); the owner's decision:
[owner-questions.md](../decisions/owner-questions.md#signal-purge-the-weekly-signal-purge-runs-in-the-openpms-api-2026-12-16)
(2026-12-16: "Moving the weekly signal purge to the OpenPMS API do this now"). The API's part: specification OpenPMS-Dental-API
`5aa80ae` (the job type `SignalPurge`, feature `SignalPurge` on `/workflow/jobs`) and the service design OpenPMS-Dental-API-Service
`0891e04` (`docs/signal-purge.md`), built by the API service's session.

## Done

- **The start-up purge is gone:** `FormOpenDental` no longer calls `Signalods.ClearOldSignals`. The preferences are still refreshed
  at that step (`RefreshLocalData(InvalidType.Prefs)`), since the start-up reads them afterwards; the comments that tied that refresh
  to `SignalLastClearedDate` are updated.
- **The logic is removed from the program:** `Signalods.ClearOldSignals` and `SigMessages.ClearOldSigMessages`, with their Middle Tier
  calls; a comment in each class says where the purge is now. Nothing else called them.
- **Kept:** the preference `SignalLastClearedDate`, which the API's job reads and sets, as a computer still on an older release does,
  so the purge happens once a week either way.
- **Tests:** `BSHELLTests.SignalPurgeMovedTests` (the start-up does not purge and still refreshes the preferences; the two methods
  are gone; the preference stays defined).

## Not done here

- The API's job, its grants (`signalod` `DELETE`, `sigmessage` `DELETE`) and its tests: the API service's session builds them from
  the service design. This release ships with the service that lists `SignalPurge`; until it is deployed nothing purges, and its first
  run deletes everything old.
