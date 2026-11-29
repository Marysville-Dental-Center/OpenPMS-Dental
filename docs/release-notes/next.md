# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.1.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.1.1 are [v0.1.1.md](v0.1.1.md).

## New permissions for the OpenPMS API's features

- **Four permissions in the security tree** (Setup > Security): Communication Contacts, Notes and Inbox; Listen to Call Recordings;
  Workflow Setup; and Analytics Drill Down. They guard features of the OpenPMS API, which this version does not use yet.
- **On upgrade**, user groups that could create or edit communication log entries get Communication Contacts, Notes and Inbox; groups with
  eServices Setup get Workflow Setup; groups with User Query get Analytics Drill Down. No group gets Listen to Call Recordings: an
  administrator grants it. A grant removed afterwards is not given back
  ([specs/openpms-api-permissions.md](../specs/openpms-api-permissions.md)).
