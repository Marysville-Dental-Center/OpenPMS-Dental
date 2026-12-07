# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.3 until it is released; the release renames it to `v<version>.md`. The notes of
0.3 are [v0.3.md](v0.3.md).

## So far

- **The office CA from Group Policy, no file needed.** A computer with no office CA file set now uses the root certificates that
  Group Policy puts in its Trusted Root Certification Authorities, and only those, for the database server and the OpenPMS API. In a
  Windows domain the installer's CA field and the tool's `/ca=` can stay blank; a CA file, where one is set, is used as before. The
  connection settings tool says where the office CA comes from and has **Use Group Policy** (`/ca=grouppolicy`)
  ([design](../specs/office-ca-from-group-policy.md)).
- **Eligibility (271) import reads frequency limits counted in years and months.** A limit such as "1 every 5 years" was imported as one a
  year. It is now imported as Every 5 Years, and every limit as one of the four frequency forms (Every # Years, # Per Benefit Year, Every #
  Months, # in Last 12 Months), as a person enters it. A limit the program cannot store, such as 2 every 3 years or 1 per lifetime, is
  shown in the 271 window and no longer imported wrong ([design](../specs/eligibility-frequency-import.md)).
- **Capture settings shows names instead of hex numbers** for a sensor driver that names its capabilities (twain-contract 1.6): the
  capability rows become lists, and the help line gives the driver's description
  ([design](../specs/capture-capability-labels.md)).
- **Fixed: Edit Claim closing after a typed payment** (staff report): closing Edit Claim without saving, after typing a payment into the
  procedure list and answering No (discard), could stop the program with "Parameter is not valid". Claim Status now goes back from its
  italic Received to its normal look without reusing a font that had been replaced meanwhile.
