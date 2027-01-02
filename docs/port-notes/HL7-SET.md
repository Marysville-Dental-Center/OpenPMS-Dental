# HL7-SET: the program's HL7 messages as a set for the OpenPMS API

The OpenPMS API takes over the exchange of HL7 messages ([design](../specs/api-hl7.md)). While the program's own writers and readers are there, they say what is right; afterwards this set does (section 9 of the design).

| File in [docs/specs/hl7](../specs/hl7/records.sql) | What |
|---|---|
| `built-in-definitions.tsv` | The six definitions that exist only in the program's code. The API's side makes it from that code; `Hl7DefinitionFileTests` builds them and compares: no difference in any message, segment, position, field or fixed text. It has no table numbers of the fields, which only HL7 Defs shows; the version of the type is the program's own |
| `records.sql` | The made-up practice: run before each case, on a scratch database only. It also sets the numbers that new rows get |
| `cases.json` | 28 outgoing messages of the built-in definitions: ADT, SIU, DFT, ACK, SRR |
| `cases-ecw-older.json` | Four of the older eClinicalWorks format |
| `incoming.json` | 59 messages with the rows each became, the error, and what only the Windows log was told |

- **The form** is that of the service's own fixtures, so the files can be used as they are. `Bugs` names the numbers of the design's section 8 where the program is wrong; `Here` is the text the API sends there, and `Why` the reason.
- **Written again** with `OPMS_WRITE_HL7_SET=1` by `Hl7SetDbTests` (`BPROCTests`); otherwise the test compares. The time and the message's own number are always the same in the files.
- **Not in it:** the messages of medical labs, whose readers have tests for each bug on both sides; TCP, folders and SFTP, which are the service's.

Found with it, and added to the design's section 8:

- **47, fixed here:** once an eClinicalWorks message had been written, messages of another definition had its formats until the program was closed (`FieldConstructor.GenerateField`; `AnotherDefinitionAfterEClinicalWorks_HasItsOwnFormats`).
- **48 to 50, for the API:** the school's "S" stands one component too far; an unknown birth date is sent as `00010101`; an answer that refuses a request doesn't say which one.
