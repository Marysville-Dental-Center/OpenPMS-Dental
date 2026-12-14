# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.4 until it is released; the release renames it to `v<version>.md`. The notes of
0.4 are [v0.4.md](v0.4.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what
the program sends, and when, in the [privacy statement](../privacy.md).

## So far

### Updates and the release key

- **A release key made over Remote Desktop now signs.** 0.4 recorded the Remote Desktop client's name as the key's computer and as the
  release's publisher, so the update server never signed and Help > Update showed the client as the publisher. The program now records
  the computer's own name. A key made over Remote Desktop with 0.4: on the update server, **Replace Release Key** in Help > Update >
  Setup once. Help > Update marks a publisher name that is this Remote Desktop session's client.
- **Sign and Publish.** On the update server that holds the release key, Help > Update offers **Sign and Publish** when the published
  release (this computer's build) is not signed with the key, for example one published before the key was made; Create Release Key
  asks **Sign the published release now?** Before, only Update Setup's Recopy signed it. How a workstation installs an unsigned
  release is unchanged ([how-to](../how-to/update-the-program.md#sign-releases-with-the-office-release-key)).
