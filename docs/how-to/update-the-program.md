# Update the program

A new version of Open PMS - Dental is installed once, on the update server, and published to the practice. Every other computer then
updates itself: nobody downloads anything.

![Help > Update: this computer's release, the published one, the update server, and Update](../screenshots/howto-update-the-program.png)

## Publish a new version

1. Update the **OpenPMS API server** first, by its own guide, to the version that goes with the new one of the program: the notes of the server's release name it. It prepares the database.
2. Install the new version on the **update server** (the computer named in **Setup > Preferences > Main Window - General >
   Miscellaneous**, **Update Server**, or any computer when none is named) with its setup.
3. Start it and sign in. With the **Update Install** permission it asks whether to publish the build; click **OK**. **Cancel** runs it on this computer only, to look at it first; publish it later. To do so, open **Help > Update** and click **Publish This Build**.

If the program refuses to publish, it says why and names what is missing: [when something is refused](../admin/move-to-the-openpms-api.md#when-something-is-refused).

## How the other computers update

- **At startup**, a computer whose build is not the published one updates to it without asking: a progress window names the version,
  and the program starts again on the new version. With a signed release and an updater that trusts the office's release key, no
  administrator is needed; otherwise Windows asks for one.
- **After the idle time** (when the computer becomes active again), it does the same, since nobody's work is open.
- **While someone works**, it never updates by itself. **Alerts (n)** counts a row from **This computer**: "A new version is available".
  Select it and click **Open** for Help > Update, or leave it for the next start.

![The Alerts window with this computer's row: a new version is available](../screenshots/howto-update-alert.png)

A computer needs the address of the OpenPMS API and a certificate for that. A computer that still runs the version before the one that works through the OpenPMS API gets its first update over its old connection to the database, so leave that connection until the update is done.

## Update now

1. Open **Help > Update**. It shows this computer's release, the published one and the update server.
2. Click **Update**. The program closes, the new version is copied, and the program starts again.

When there is nothing to do, the window says why: up to date, a newer build here that the update server must publish first, or a Debug
build.

## Sign releases with the office release key

With a release key, the other computers install updates without an administrator.

1. On the **update server**, open **Help > Update > Setup** (needs **Security Admin**). **Update server** names it; another computer's
   name or "Not named" means this is not the computer to do it on.
2. Click **Create Release Key**. Windows asks for an administrator. Keep a note of the **fingerprint** the program shows.
3. If a release is already published, the program asks **Sign the published release now?** Click **Yes**. Later, Help > Update offers
   **Sign and Publish** whenever the published release of this build is not signed with the key (needs **Update Install**).
4. Publish as before: releases published on this computer are now signed.
5. On each other computer, the next update (or **Help > Update > Trust Release Key**) shows the fingerprint and asks an administrator,
   once, whether to trust it. Compare it with your note, then click **Yes**.

![Update Setup on the update server with the release key and Replace Release Key](../screenshots/howto-update-release-key.png)

Help > Update's **Published** row says whether the release is signed, and **Updates here** whether this computer installs it without an
administrator. **Replace Release Key** makes a new key; every computer then needs the administrator's Yes once more.

## Change how often it checks

In **Help > Update** > **Setup** (Update Setup), set **Check for a new version every** _n_ **minutes** (default 30; 0: never) and click
**Save** (needs **Security Admin**).

## Reference

- [Installing in an office: updates](../admin/installing.md#updates)
- [Release process: what the other workstations do](../develop/release-process.md#what-the-other-workstations-do)
- [Design: UPDATE-CHECK](../specs/update-check.md)
- [Design: the updater service and the release key (UPDATE-SVC)](../specs/update-service.md)
