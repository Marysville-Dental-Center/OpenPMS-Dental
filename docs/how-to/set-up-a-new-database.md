# Set up a new practice

For a practice that begins with Open PMS - Dental: the server with an empty practice in it, the first administrator, and the computers. A practice that has Open Dental reads [Move from Open Dental](move-from-open-dental.md) first.

![The connection settings tool, where a computer gets the address of the OpenPMS API and its certificates](../screenshots/howto-db-settings.png)

## What you need

| | |
|---|---|
| **A server with Linux** for the OpenPMS API | [OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service), with its own guide, `packaging/INSTALL.md`. It says which systems and what computer; a virtual computer on a Windows server will do. The server doesn't run on Windows |
| **A Windows domain** (Active Directory) | everybody signs in with a Windows account of their own. Without a domain nobody can |
| **Windows 11** on every computer, in the domain | the connection needs TLS 1.3 |
| **The setup** of the version that the notes of the server's release name | `OpenPmsDental-<version>-Setup.exe`, from this project's releases |
| **Somewhere else for backups** | the server makes them at night; take a copy out of the building |

Not with this version: messages with other programs by HL7, and sending claims electronically in Canada ([what works there](claims-in-canada.md)).

## Steps

1. **Set up the server by its guide,** as far as the recovery copy. It installs the database, loads the empty practice, makes the practice's certificates and opens its port. You make none of that yourself: no database, no account, no certificate.
2. **Name the first administrator.** On any computer of the domain, make the small file with the facts about that person's Windows account. The script, `Read-WindowsAccount.ps1`, comes with the server, and is in `tools/WindowsAccount` of this project:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Read-WindowsAccount.ps1 <account>
   ```

   It writes `openpms-windows-account.json` in the present folder. Take it to the server within the hour and link the account there, as the server's guide says.
3. **Have the server make the folder for the workstations** (the server's guide). Put the setup into it, after you have [checked the file](../admin/installing.md#workstations).
   Whoever has this folder can speak to the server as Open PMS does: carry it on a USB stick, put it on no share, and delete every copy when you are done.
4. **On each computer,** right-click `connect.cmd` in the folder and choose **Run as administrator**. It installs Open PMS and, where it is missing or too old, Microsoft's Visual C++ runtime (for a computer without internet put [its file](https://aka.ms/vs/17/release/vc_redist.x64.exe) into the folder), connects the computer, and has to say **CONNECTED**.
   It says something else? [When a computer doesn't connect](../admin/when-a-computer-does-not-connect.md).
5. **The first administrator signs in to Windows** on the computer that is to hand out the updates later, and starts Open PMS. It opens without asking, as the user `Admin`. It asks whether to publish this release: click **OK**.
6. **Name that computer** in **Setup** > **Preferences** > **Main Window - General** > **Miscellaneous**, **Update Server**, and [make the release key](update-the-program.md#sign-releases-with-the-office-release-key). Then the other computers install updates without an administrator.
7. **Add the users** in **Setup** > **Users and Security** > **Security**, and [link each to a Windows account](link-users-to-windows-accounts.md). Link a second administrator on the same day: one alone can lock the practice out.
8. **Enter the practice's settings:** its name, address and phone, the providers (two placeholders, `DOC` and `HYG`, are there to rename), operatories, schedules, fee schedules, and the texts of the procedure codes. The list has the codes only; the texts belong to the American Dental Association.
   There is no images folder to set: images lie on the server, in the folder that you named there.

## What is off until you turn it on

| | Where |
|---|---|
| **Claims** | They go out electronically through a clearinghouse that Open PMS has a connection to, such as EDS or Vyne Dental: open an account of your own there (ask before you sign up whether they take claims from Open PMS), turn on **Legacy Open Dental claims**, and make the clearinghouse the default. DentalXChange is built in too, but it needs an ID that DentalXChange gives to the programs it works with: ask them first whether your practice can have one. Without it nothing is sent ([which clearinghouses, and how](send-claims-through-your-own-clearinghouse.md#which-clearinghouses)). Or print them |
| **E-mail** | add the practice's address ([how](set-up-email-through-the-openpms-api.md)) |
| **Reminders, statements and the other work by the clock** | look at each job in **Setup** > **Manage** > **Workflow**, and use **Preview** before you turn one on ([how](use-the-workflow-window.md#turn-a-job-on-or-off-or-change-it)) |
| **The recall sync** | on the first day an alert says that it has no time. Set one in **Setup** > **Advanced Setup** > **Scheduled Processes** |
| **Texts and faxes** | the server's guide says which service it works with and where its settings are |
| **Links to other programs and companies** | each in **Setup** > **Program Links**; all are off |
| **Online scheduling, patient forms** | [online scheduling](set-up-online-scheduling.md), [patient forms](set-up-patient-forms-and-the-patient-app.md) |
| **Dictation** | needs a transcription computer ([how](set-up-dictation.md)) |
| **Sensors and cameras** | [the capture guide](../admin/intraoral-capture-setup.md), before the first patient |
| **The supply inventory** | [track inventory](track-inventory.md) |

Backups run from the first night. [See that they are made](see-that-backups-are-made.md), and try once to put one back.

## More

- [Installing in an office](../admin/installing.md): the setup, its switches, updates.
- [Set up the OpenPMS API on a computer](set-up-the-openpms-api.md): one computer by hand, without the folder.
- What the empty practice holds, and how to load it into a database of your own, for a test for example: [db/README.md](../../db/README.md).
