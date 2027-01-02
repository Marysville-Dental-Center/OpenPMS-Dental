# The daycare leaves the program (DAYCARE-REMOVE)

Status (2027-01-01): **built, in 1.1.** The owner, asked whether the daycare may be left out of the web app for good: "Yes, and remove it from Windows too"
([decision](../decisions/owner-questions.md#the-daycare-goes-hl7-and-canadian-claims-come-2027-01-01)).

Open Dental's daycare is a child care center's own: rooms with children and teachers, parents who check a child in and out with a badge, and how many teachers a room needs. Open Dental's schema for practices does not have
its tables (`SchemaVerifier.ArrayHqOnlyTables`), and no window of the program turned it on: it showed only where the preference `ChildDaycare` was set by hand.

## 1. What went

- **The windows:** `FrmChildCareMap`, `FrmChildCheckIn`, `FrmChildCheckInBadge`, `FrmChildEdit`, `FrmChildMapLog`, `FrmChildParentEdit`, `FrmChildParentLinkEdit`, `FrmChildParents`, `FrmChildRoomEdit`, `FrmChildRoomLogEdit`, `FrmChildRoomLogs`,
  `FrmChildRooms`, `FrmChildTeacherSelect`, `FrmChildren`.
- **The ways to them:** the buttons Daycare and Daycare Check-In in the Manage module, and the permission Child Daycare Edit in the security tree. There was no menu entry, no box in Show Features, no start argument and no sign-in of its own.
- **What the time clock did for it:** the row in `childroomlog` at a clock-out, and the signal `Children` at every punch.
- **The classes of its five tables** (`Child`, `ChildParent`, `ChildParentLink`, `ChildRoom`, `ChildRoomLog`), with what read and wrote them; its tests and its rows in the lists of windows, reads and writes.

## 2. What stays

- **The stored numbers and names,** reserved so that nothing stored changes its meaning: the permission 256 (`ChildDaycareEdit`), the signal 113 (`InvalidType.Children`) and the preference `ChildDaycare`. Stored as on, the preference has no effect. The
  signal, sent by a computer with an older version, does nothing. A right that was granted stays stored, and nothing asks for it.
- **The tables, where a database has them.** The program neither reads nor drops them; the schema's checks and the steps of old versions name them as before.
- **What only looks like it:** the time clock, time cards and schedules of employees; guardians and the children of a family; Child as a patient's position and as the relation to a subscriber; the recall type Child Prophy; public health screenings and schools;
  the badge of a user for signing in; parent and child fields of an eForm.

The generated API client had no operation of the daycare. `DaycareGoneTests` holds all of this.
