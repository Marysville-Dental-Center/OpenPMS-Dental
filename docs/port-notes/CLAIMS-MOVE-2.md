# CLAIMS-MOVE-2: the estimates' saving paths through the OpenPMS API (program part, built)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 4.1 and 7. The operation: `recomputeClaimEstimates` of
the specification (OpenPMS-Dental-API), generated in the client (6e04c4d5f).

## Done

- **The saving paths:** with the claims switch true, `Procedures.ComputeEstimates` (the full overload, `saveToDb` true, so also the short
  overload) and `Procedures.ComputeEstimatesForAll` call `recomputeClaimEstimates` instead of the program's estimate code
  (`ClaimEstimatesRouted`, `ApiClaims.MakeRecomputeRequest`): the patient, the procedures (`ComputeEstimatesForAll` in one call, the Canadian
  labs left to their parents when the caller says so; nothing sent for none) and the flags `IsInitialEntry`, `IsClaimProcRemoveNeeded`,
  `UseProcDateOnProc` (left out when false).
- **What the caller's list holds after it,** as the program leaves it: rows updated in place (the same objects); the patient's rows read
  again when a row was added; deleted rows taken out only with `isClaimProcRemoveNeeded`; a treatment-planned procedure's `TaxAmt` set
  from the API's answer (`TaxAmts`, OpenPMS-Dental-API 7897e7e: the API saves it, a deviation of the design's section 7), or, when the
  answer has none, from the rows (not for the hygiene fee's copy).
- With the switch false, or `saveToDb` false, nothing changes.
- **Tests:** `OpenPmsApiTests.ClaimEstimatesApiTests` (7: the body and the in-place update with the deleted row taken out; false flags
  left out and deleted rows kept; an added row reads the patient's rows; `ComputeEstimatesForAll` in one call with and without the labs; a
  `409` problem comes back as `ApiException` with nothing read; not served or `saveToDb` false never calls the API), on the claims fake
  `FakeClaimsApi` (every claims operation of the client, answers queued per operation, the calls recorded).

## Not done here

- **The computation paths** (`saveToDb` false, Add Estimate, the Treatment Plan lists, Edit All Procedures): `previewClaimEstimates`,
  in the client since bc5e25155, routed in CLAIMS-MOVE-8 (design, section 4.1).
- **The calls that compute before the procedure is saved** (design, section 7: Edit Procedure's fee, code change, No Bill Ins and
  treatment-planned fee; Treatment Plan's Update Fees; Edit Appointment's and Appointment Procedures' Add): fixed in their windows' piece,
  CLAIMS-MOVE-8.
- **The callers' extra arguments** (one plan and `isForOrtho`, empty plan lists, `histList` and `loopList`): gap G13.
