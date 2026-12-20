# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.5.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.5.1 are [v0.5.1.md](v0.5.1.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what
the program sends, and when, in the [privacy statement](../privacy.md).

## So far

- **Print Progress Notes no longer closes the program** when the printer refuses to start a page (offline, unreachable, removed, or a
  driver that gives no page): Chart says which printer refused and what to check. Any other print or preview whose printer refuses a page
  shows a message and the program keeps running, with a crash report for support.
- **Dragging the tooth chart is smooth:** a frame shows the new size while you drag, and the module is laid out once when you let go
  (it was laid out at every step of the mouse, which lagged).

## To do before the release

- Re-render the how-to picture of **Setup** > **eForms**, **Patient App** tab (`howto-eforms-patient-app.png`, EFormsWindowGallery
  `HowToScreenshots_EForms`) on a connected desktop, so it shows the **Patient portal** rows (0.5's and 0.5.1's known limitation); the
  release renames this file without this section.
