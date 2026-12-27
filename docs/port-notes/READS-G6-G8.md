# READS-G6, G7, G8: the switch, the guard and the two lists

Three pieces of the groundwork for [reading through the OpenPMS API](../specs/api-reads.md#151-groundwork-rd-0). None changes what the program does: no area is read through the API yet.

## G6: is an area read through the API?

`ApiRouting.IsReadRouted(ApiArea)`, beside `IsRouted`, which speaks of saves. `ApiRouting.AreasReadInThisBuild` is the switch and is empty. A release that moves an area's screens adds the area there, once and for every computer.

- **Off, it asks nothing:** no address, no capabilities, no preference. A test counts it.
- **On, there is no way back to the database.** It answers yes, or it throws the exception for an API that is away or too old, as `IsRouted` does for an area without a setting.
- **The operations come first.** `GetReadOperationIds` names what an area needs of the service. It is empty for each area, and an area without a name there counts as not served, so nobody can switch one on by the list alone.

The tests are in `tests/OpenPmsApiTests/ReadAreaTests.cs`. One holds the rule that a screen must not show a table that is still written directly: such a write raises no event, and other computers would show the old state. It reads the tables of each area from [api-reads.tsv](../specs/api-reads.tsv) and the direct writers from `tests/ProjectFileTests/DirectWriters.tsv`.

**Open, for the package that moves claims:** claims have a setting, so they are never in `AreasInThisBuild`. The rule therefore holds back every area whose screens show a claim table. That is right as long as a practice can save claims directly.
