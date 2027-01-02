# Move a practice to the version that works through the OpenPMS API

For the administrator of a practice that has Open PMS already. From this version on, the program reads and saves the practice's records through its own OpenPMS API server, and everybody signs in with their Windows account. This page says what has to
be ready, what happens on the evening, and until when the practice can go back. The menus are named as in the new version. In version 0.5.3, **Security** and **Data Paths** stand directly in **Setup**.

A practice that comes from Open Dental follows the [adoption runbook](adoption-runbook.md) instead; the preparation below holds for it too.

> **Not yet, unless your server's guide has the steps for it.** Your database fits. The tool that moves an existing database to the public server ([OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service)) isn't finished yet: please wait for it, go on with the version that you have, and don't try it with your practice's data.
> The preparations below that need no server can be done today: Windows accounts, permissions, badges, clearinghouses, and the list of computers.

Two people do the work. This page calls them **the administrator** (of Open PMS, with the permission Security Admin) and **the server's administrator** (who looks after the server, the Windows accounts and the backups). They can be the same person.

## First: find out what stands in the way

Three steps, in this order. Do them when you begin to prepare, and again after each piece of work.

**1. Windows Accounts.** Open **Setup** > **Users and Security** > **Security** > **Windows Accounts** ([how](../how-to/link-users-to-windows-accounts.md)). It asks the domain whether each account is there and active, which the release check doesn't. Link every user who signs in, and at least two administrators. Let each administrator start Open PMS once in their own Windows session.

**In version 0.5.3 this window doesn't exist.** There, turn on domain login first ([step 3](#some-weeks-before); in **Setup** > **Security**, **Global Security Settings**). Then open each user in **Setup** > **Security**, click **...** beside **Domain User** and pick the account. The release check names the users who still have none.

**2. The release check.** The server's administrator runs it on the practice's server, with the new version, while everybody works on with the version before. It only reads. The server's guide for administrators has the command. The answer has three parts:

| Part | For example |
|---|---|
| what stops the release | messages by HL7, a practice in Canada, no administrator who is linked to a Windows account, a default connection for claims in the format 4010, images that the server can't read |
| what somebody has to do before | users without a Windows account, clearinghouses with the format 4010, a clinic without what a claim needs, computers that have never reached the server, a card company that is not switched over, claims and card payments that nobody has settled |
| what is good to know | saved queries that end, the permissions that a user group lacks |

**3. A walk through the rooms, with the list of computers.** A computer whose Open PMS is closed may be missing from the list. Write down every computer that has Open PMS and isn't on it: each needs the server's address and a certificate, too.

Choose the evening only when nothing is left in the first part. Some lines of the second part are for the time right after the installation; keep them for step 7 of the evening.

## Can this practice take this version?

| If the practice | Then |
|---|---|
| does not have the OpenPMS API server | stay on the version before |
| has no Windows domain (Active Directory) of its own | set one up first. Without a domain nobody can sign in |
| exchanges messages with other programs by HL7, or uses eClinicalWorks | stay on the version before. This version has neither |
| is in Canada | stay on the version before. The server and the program refuse this version there |
| keeps its images in Dropbox | the server has to reach them first. The release check says what to do before, and right after the installation |
| has computers with a Windows before Windows 11 (or Windows Server 2022) | replace or upgrade them first: the connection to the server needs TLS 1.3, which older ones don't have |
| calculates the EHR quality measures (Measure Calc) in Open PMS | stay on the version before. The window says that it isn't available |
| takes cards through X-Web, EdgeExpress (Global Payments V1), Global Payments V2, PayConnect or PaySimple | the server has to [make their calls](#card-companies). Try it before the evening. X-Charge needs nothing |

## Some weeks before

| | What | Who | Ready when |
|---|---|---|---|
| 1 | **The OpenPMS API server** runs, and every computer has its address, the office CA and a client certificate, set with the settings tool that it has now. A computer that connects to the database with a password has no certificate yet | server's administrator | **Test API** is green on every computer ([how](../how-to/set-up-the-openpms-api.md)) |
| 2 | **Each person has a Windows account of their own**, and every user is [linked to one](../how-to/link-users-to-windows-accounts.md) | both | the release check names no user without a Windows account |
| 3 | **Domain login is on**, with the domain's path, in **Setup** > **Users and Security** > **Security**, **Global Security Settings**, and **two administrators** have started Open PMS once in their own Windows session | administrator | Open PMS opened for both without asking |
| 4 | **Badges:** only a linked user's badge works | administrator | everybody in the list of badges is linked |
| 5 | **Who may do what:** look through the permissions of each user group | administrator | each group has what its work needs, by ["Who may do what"](../release-notes/v1.0.md#who-may-do-what-and-rules) in the release notes |
| 6 | **Clinics:** staff who are limited to clinics see only the clinics that are ticked for them. Entries without a clinic are shown to everybody | administrator | the ticked clinics of each limited user are right |
| 7 | **Clearinghouses:** claims go out in the format 5010 only | administrator | no connection in **Setup** > **Family / Insurance** > **Clearinghouses** is set to 4010 |
| 8 | **User Query**, saved queries and report files of the practice's own end | administrator | you have a list of those that staff use, and which built-in report has the same figures |
| 9 | **Other programs and plug-ins** that work with the database or with the server: [some stop on the evening](#programs-beside-open-pms) | administrator | each maker has been asked, and there is a list of those that are stopped or kept out on the evening |
| 10 | **Backups** are made by the server, not by Open PMS | server's administrator | one has been restored on another computer, and it was good. The time that it took is written down |
| 11 | **Card companies:** each one in use has been [tried through the server](#card-companies) on a test installation, and is named in the settings of the practice's server | server's administrator | a sale and a void with the company's test system went through, and the release check no longer names the company |
| 12 | **The database connection of the computers** is written down and kept safe: server, database, user, and the password where one is used. The version before asks for it if the practice goes back | server's administrator | it is on paper, not on the server |
| 13 | **The shared image folder** stays connected on every computer. This version doesn't open it: it gets each picture from the server. But the version before needs it if the practice goes back, and other programs may use it | server's administrator | each computer still opens the folder |
| 14 | **The release key** is made on the update server, and its fingerprint is written down ([how](../how-to/update-the-program.md#sign-releases-with-the-office-release-key)). It can be done with version 0.5.3, days before. From this version on, a computer that trusts the key installs only what is signed with it | administrator | **Help** > **Update** shows the release as signed |
| 15 | **Staff** know [what is different](../how-to/what-is-different-for-you.md), how to [sign in](../how-to/sign-in.md) and [what works while the server is away](../how-to/when-the-server-is-away.md) | administrator | everybody has read the three pages |

Choose an evening before a quiet day, with both people there on the next morning.

### Card companies

From this version on, the server makes the calls to these card companies and keeps their logins. Where a terminal or a form at the desk still needs one, the computer gets it for that transaction. Whoever runs the server switches each company over on purpose. Nothing does it by itself.

1. Try each company with its test system on a test installation of the new server, not on the practice's own.
2. Some days before the evening, name the companies in the settings file of the practice's server, in `API_CARD_CALLS_BY_SERVER`, with commas between several. The server that runs now takes no notice of it.
3. Run the [release check](#first-find-out-what-stands-in-the-way) again. It reads the line as the new server will: a name that it doesn't know is an error, and a company in use that isn't named is in the list.

| The practice uses | Name in the setting |
|---|---|
| X-Web | `XWeb` |
| EdgeExpress (Global Payments V1) | `GlobalPaymentsV1,GlobalPaymentsV1Web` |
| Global Payments V2 | `GlobalPaymentsV2` |
| PayConnect | `PayConnect` |
| PaySimple | `PaySimple` |

Until a computer has the new version it goes on taking cards by itself. **Leave the logins of the card companies where they are.** A computer that still runs the version before needs them for each card, and so does the practice if it goes back.

### Programs beside Open PMS

| The practice has | Then |
|---|---|
| a program that reads the database with an account of its own | it goes on for now. In the end it has to read through the OpenPMS API |
| a program that takes its connection from this computer's `FreeDentalConfig.xml`, or uses the account of the workstations | give it settings and an account of its own before the evening. The new setup takes the connection out of that file, and later the account is locked |
| a plug-in | ask its maker whether it works without a connection to the database. One that uses the program's own way into the database stops |
| the Central Manager | it never was part of the program that is installed, doesn't work through the OpenPMS API, and has left the source. What it wrote into the practice (users, user groups, a lock date) stays; from 1.1 on it is changed in the program like everything else ([how](../specs/central-manager-removal.md)) |
| several database servers that copy each other, each with its own image folder | the practice's image folder counts for every computer, or the folder that is set for a computer in **Setup** > **Advanced Setup** > **Data Paths** |

## On the evening

Do the steps in this order. Go on only when the check is right. Until step 7 stopping costs nothing: turn on again what was turned off, and work on with the version before. After it only the [backup](#going-back) leads back.

| | Step | Who | Check |
|---|---|---|---|
| 1 | Finish what is open: click **Get Reports** in Insurance Claims, settle the claims and card payments that the release check names (in **Card Transactions** under **To settle**; version 0.5.3 doesn't have that window yet), file **Unsaved photos** and **Unassigned captures** on the computers with a camera or a sensor | administrator | nothing is left in these places |
| 2 | Write down four figures: the totals of the aging report, of last month's Production and Income, the number of appointments of tomorrow, and the balance of one family that you know | administrator | they are on paper |
| 3 | Everybody closes Open PMS, on every computer, also where nobody sits. Turn off tablets that patients use. Stop other programs that write into the database or the image folder | administrator | nobody is in the program |
| 4 | Stop the OpenPMS API server, and keep out what reaches it from outside, a website where patients book, for example, until step 9. Else a patient can book something that is gone when the practice goes back | server's administrator | the server is stopped, and the website says that it can't be reached |
| 5 | **Turn off what sends:** the server's jobs that text, mail, submit claims, charge cards, or change accounts. Write down which were on and when each would have run next. The new server starts to work as soon as it is installed, before you have decided to stay; and the backup then holds them turned off, so that a way back begins quietly too | server's administrator | the list of jobs shows them off |
| 6 | Run the release check for the evening, by the server's guide: a [card company](#card-companies) that isn't named and a computer with Open PMS open stop the release now, too. Then **make the backup that the practice can go back to:** the database, the server's own records, and the images, all from the same moment. The check comes first, so that no program that is still open writes while the backup is made | server's administrator | nothing stops the release. The backup is complete, has its time in its name, and is kept apart from the daily ones |
| 7 | Install the new version of the OpenPMS API server and start it. It brings the database to the new version. While a computer still has Open PMS open the server changes nothing and [names the computer](#when-something-is-refused) | server's administrator | its health check is good, and what the release check lists for right after the installation is done: for example the workstations' certificate marked as that of Open PMS, without which the log-on window shows no names and no badge works. From now on the version before can't open the database |
| 8 | Install the new version on the update server only, and sign in. It asks whether to publish: **click Cancel**, and it runs on this computer only. Compare the four figures of step 2, and check [what comes before you decide to stay](#before-you-decide-to-stay). Until you publish, one computer has to go back, not all | administrator | the program opened without asking, or took your Windows password. The figures are equal, or the release notes say why not: some reports now count what they left out |
| 9 | **Decide to stay,** and publish the version: **Help** > **Update** > **Publish This Build** ([how](../how-to/update-the-program.md)). Where there is a release key, Windows asks for an administrator to sign it. Let the website in again | both | **Help** > **Update** shows the new version as published |
| 10 | Start Open PMS on every other computer and let it update by itself. **An administrator of Windows is needed once at each,** since this version brings a new updater; where the office's release key isn't trusted yet, they compare its fingerprint and click Yes. When somebody else's password allowed the update, Open PMS doesn't start by itself afterwards: close the window that says so, and start it from the desktop. Don't run the new setup there before step 9 is done: it takes out the connection by which the version before gets the update | administrator | **Help** > **About** shows the new version and the server |
| 11 | On each computer: print a page, scan or take a test image if it has a device, and run the card terminal's own test if it has one | administrator | each works |
| 12 | Turn on again what step 5 turned off, one by one, and the other programs of step 3. A job doesn't make up for every run that it missed: look at the reminders for the next days, and at **Procedures Not Billed** the next morning | server's administrator | every job of the list is on |

### When something is refused

| Message | Why | What to do |
|---|---|---|
| The server names computers and doesn't change the database | Open PMS was open there in the last 7 minutes. A program that is open would go on writing in the old way | close it there. A computer that was switched off without closing the program counts for 7 minutes too. Then start the server again |
| A computer with the version before says that the database is of a newer version, and closes (exit code 172) | the server has done step 7 | nothing before step 9. After it, start the program again: it updates |
| The new version isn't published because of card payments (exit code 180). It names the companies | the server can't make a company's calls yet, or the company isn't named in its settings | [name the company](#card-companies), start the server again, then the program |
| The new version isn't published because of HL7 messages (exit code 178), or doesn't start because the practice is in Canada | this version can't do that work. The release check says so days before | [go back](#going-back). Nothing is lost on the evening |
| A script of your own that starts the program with `IsSilentUpdate=true` ends at once (exit code 182) | that way needs a connection to the database, which the program doesn't have any more | take it out of the script. Each computer takes the published version by itself when the program is started |
| The new version doesn't start (exit code 179) and names areas that don't go together | what it does through the server and what it does with the database don't fit together. That is a mistake in the build, or the server hasn't brought the database to the new version | look whether step 7 ended well. If it did, [go back](#going-back) and tell whoever made the build |

The version before can't be used after step 7, whatever a message says about going on with it. Either the reason goes away on the same evening, or the practice goes back to the backup.

### Before you decide to stay

Check these in step 8, on the computer that has the new version, before it is published. If one is wrong and can't be put right, [go back](#going-back).

- Two administrators and two other people can sign in, one of them with a badge if you use badges.
- Open a patient in each module. Open the schedule of today and tomorrow, and an X-ray.
- For a test patient: make an appointment, move it and delete it; enter a payment and delete it.
- Look at a claim that waits to be sent. Its **Missing Info** is empty, or says something that is true.
- **Manage** > **Backup** shows the backup's time, and says that the backups are as they should be. It says that none are set up where nobody has told the server where to read about them; that is no reason to go back.

## Going back

**There is one way back: the backup of step 6.** The version before refuses the database that step 7 has changed (exit code 172), and no other backup is of the right moment. The backup brings the practice to that evening. Everything that was entered since is lost: appointments, notes, payments, claims.

**So decide before the first patient.** On the evening nothing is lost. After a morning of work somebody has to enter that morning again, and after a day it is hardly possible. Agree beforehand who decides, and by what time.

1. Everybody closes Open PMS. Stop the OpenPMS API server first, since it also works by itself, and the other programs of step 3.
2. If patients were seen already: print the schedule, and write down each payment, note and claim since the evening. **A card that was charged and a claim that went out have happened,** also when the program knows nothing of them any more. Enter them
   again by hand. Never charge or send them again.
3. On each computer, look for X-rays, photos and punches [that still wait there](../how-to/x-rays-that-wait-on-a-computer.md). Export the pictures and write down the punches.
4. If patients were seen already, keep a copy of the database as it is now, so that nothing is lost for good. Then put back the database and the server's own records from the backup of step 6. **The images stay as they are:** files that were added since do no harm, and putting the folder back would delete them.
   The API server goes back to its version before too: the new one works only on the new database. The server's guide for administrators says how. Where other programs keep their databases on the same server, look before whether they go back with it.
5. Uninstall the new version on every computer and install the version before. Its setup opens the settings tool where the connection is gone: type the server, database and user again, and the password where one was used. The certificates are still there.
6. Compare the four figures of step 2. Then turn on what step 5 turned off, one by one, and let the website in again.

A mistake in one window, a missing permission or a person who can't sign in is no reason to go back. Those are put right in the new version.

## The first days

- **On the first morning** an administrator is there before the others. Most calls are about signing in and about permissions.
- Somebody can't sign in: look at the message ([what each means](../how-to/sign-in.md#when-it-doesnt-work)), and at their line in **Windows Accounts**.
- A window asks for a permission: decide whether that person's group should have it, in **Setup** > **Users and Security** > **Security**.
- A badge doesn't work: open the user in **Security** and swipe the card in the **Badge ID** box. The whole number has to be there, and each number belongs to one user.
- Somebody who is limited to clinics sees too little: tick their clinics in **Security**, on the user's **Clinics** tab. **Database Maintenance** names the users who have none.
- Look at **Alerts** several times a day: what the server could not finish by itself stands there.
- After a week, look once more at the list of queries that staff miss.

**When every computer has the new version** and the practice won't go back. The program can't show which computers have it: go through the rooms with a written list of all computers, laptops and rarely used ones too, and tick each one off when **Help** > **About** there shows the new version. Then:

1. Take the old database connection out of the computers. An update by itself leaves it in the settings file, with its password, though the program doesn't read it. Run on each computer, as an administrator, in the program folder: `OpenPmsDentalDbSettings.exe /removedatabase /silent`. A computer that was set up
   with the new setup has done it already.
2. The server's administrator locks the database account of the workstations. Not on the evening itself: a computer that hasn't updated yet needs it. A program [beside Open PMS](#programs-beside-open-pms) that uses this account stops then.
3. The logins of the card companies may go from the program links only now. As long as one computer still takes cards with the version before, they have to stay.

## What is gone, and what takes its place

| Gone | Instead |
|---|---|
| Open PMS passwords, "log on as Admin" | the [Windows account](../how-to/sign-in.md) |
| User Query, saved queries, report files of your own | the built-in reports, [for any period](../how-to/run-a-report-for-any-period.md) |
| Claims in the format 4010 | 5010 |
| Backups made by Open PMS, and its copy before Remove Old Data and big repairs | the server's backups. Open PMS [shows them and asks for one](../how-to/see-that-backups-are-made.md) |
| HL7, eClinicalWorks, the calculation of EHR quality measures, the requests to Canadian networks | not in this version |
| Settings for a report server, a copy of the database for reading, and an archive server in the program | they are set up on the server |
| The wiki: its pages, lists and search | nothing in the program. The pages stay in the database. Get them out BEFORE the update, in version 0.5.x: Wiki, **Setup**, tick **Keep a read-only copy**, choose a folder, **Export Now**, then **Open** to look at it. Any browser shows the pages and their pictures afterwards. Lists, drafts, archived pages and older versions are not in it: copy those by hand. It needs the Setup permission |

More: [the design of the move](../specs/api-reads.md), [installing](installing.md).
