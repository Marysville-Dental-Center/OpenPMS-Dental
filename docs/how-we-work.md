# What we hold to, and how we work

Open PMS - Dental is written for one dental practice and published for anyone to use.

## Philosophy

- **Open, all the way down.** Every file the setup installs has published source. Closed libraries are rebuilt in the open or removed. Nothing is decompiled.
- **Nothing phones home.** The program talks to no vendor server of its own. Patient data, images and the program's services stay on the office network. Integrations talk directly to their vendor, stay off until the office turns them on, and carry no advertising or recommended vendors.
- **Nothing is cut.** Every feature and every test is kept and ported, also ones a given office does not use, unless the owner deliberately removes one. What a version doesn't have, [its notes](release-notes/v1.0.md#what-ends) say.
- **Familiar to staff.** The database follows Open Dental's schema, and the workflows stay where staff expect them. So an Open Dental practice's database fits; the tool that moves it to the new server [isn't finished yet](../README.md#is-it-for-your-practice).
- **Current and native.** .NET 10, 64-bit, the newest stable version of every library from official sources, and each vendor's native 64-bit interface first.

## How we work

- **Re-implemented, not merged.** Open Dental's public source stops at 24.3.63. Features of later versions, through 26.2, are written again from Open Dental's public manual, release notes and database documents; the schema follows Open Dental 26.2.
- **Small packages.** Every change is a package with a plan, a port note in [docs/port-notes/](port-notes/) and its own tests. It gets an independent review and reaches `main` only after a full build and the test suites pass.
- **Practice-neutral and synthetic.** No practice names, server names or developer paths in tracked files; tests use synthetic data on scratch databases that they drop afterwards. A test checks every tracked file for the names.

The decisions behind it, with dates, are in [decisions/owner-questions.md](decisions/owner-questions.md); what is checked before a change reaches `main` is in [develop/testing.md](develop/testing.md).
