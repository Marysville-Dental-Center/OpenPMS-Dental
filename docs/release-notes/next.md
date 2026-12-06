# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.3 until it is released; the release renames it to `v<version>.md`. The notes of
0.3 are [v0.3.md](v0.3.md).

## So far

- **Eligibility (271) import reads frequency limits counted in years and months.** A limit such as "1 every 5 years" was imported as one a
  year. It is now imported as Every 5 Years, and every limit as one of the four frequency forms (Every # Years, # Per Benefit Year, Every #
  Months, # in Last 12 Months), as a person enters it. A limit the program cannot store, such as 2 every 3 years or 1 per lifetime, is
  shown in the 271 window and no longer imported wrong ([design](../specs/eligibility-frequency-import.md)).
- **Capture settings shows names instead of hex numbers** for a sensor driver that names its capabilities (twain-contract 1.6): the
  capability rows become lists, and the help line gives the driver's description
  ([design](../specs/capture-capability-labels.md)).
