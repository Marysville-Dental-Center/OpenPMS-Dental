# ASK-ONLY-USED: the program asks for the operations that it calls, and for no others

**Date.** 2027-01-01. **Status.** Built. **Why.** Before it uses an area or a feature, the program asks the server whether it serves every operation of that area's list (`ApiRouting.GetOperationIds`,
`GetReadOperationIds` and the lists beside them). One missing name closes the whole area. Fourteen names stood in those lists that nothing in the program calls, so the server could never take one of
those operations away.

## What changed

| Out of the list of | Names | Why nothing calls them |
|---|---|---|
| Maintenance (`ApiRouting`) | `createMaintField`, `getMaintField`, `updateMaintField`, `deleteMaintField`, `createMaintStep`, `getMaintStep`, `updateMaintStep`, `deleteMaintStep`, `getMaintRecordValue` | An item is saved whole, with its steps and results (`saveMaintItemSetup`), and a record with its values |
| Setup lists (`ApiSetupLists`) | `getAllApptFieldDefs`, `replaceApptFieldDefs` | An appointment field is saved by itself, and moved with `reorderApptFieldDefs` |
| Clinical (`ClinicalOperations`) | `deleteDiseaseDef` | A problem is deleted with the list that is saved (`replaceDiseaseDefs`) |
| Statements (`ApiStatements`) | `markStatementMailingMailed` | No window marks a statement as mailed |
| To mail in Claims to Send (`ClearinghouseApiClient.OperationIdsMailings`) | `getClearinghouseMailing` | The window reads the list and the document |

The lists of setup and of clinical took every operation of a table together. For a table of which the program doesn't call them all (`ApptFieldDef`, `DiseaseDef`), they are now named one by one.

`docs/specs/api-areas.json`, which a server reads, is written anew. **The server must keep these fourteen operations while programs up to 1.0.5 are in use:** those still ask for them.

## The test

`AskedForIsCalledTests.EveryOperationAskedFor_IsCalled` reads the compiled program and fails for each name that is asked for and that nothing calls. It counts an operation as called where

- its description (`ApiOperations.X`) or its name is used outside the lists and outside the questions about an operation (its words in a message, whether it may be sent again), or
- a row of its table is read or saved (`ApiRows`, `ApiRowAdapter`, `ApiRowReader`, `ApiRowTables.Get<T>()`), also through a helper that takes any row or any table's description.

It does not see whether the code that calls is ever reached, and it says nothing about an operation that is called without being asked for.
