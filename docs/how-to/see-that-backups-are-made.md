# See that the backups are made

Your server's administrator sets up the backups; Open PMS shows whether they work. This is for the administrator of Open PMS, once a week.

## Look at the last backup

![Backup: the last good backup, how often one is made, and when one was last restored for a trial](../screenshots/howto-backup.png)

1. In the **Manage** module, click **Backup** (needs the permission **Backup**).
2. Read when the last backup was made, and whether it was good.
3. Is it older than a day, was it not good, or does the window say that no backups are set up? Tell whoever looks after the server, on the same day.

Staff with the permission **Backup** get an alert when there is no good backup.

A backup counts only when somebody has restored it once. Have it tried on another computer at least once a year.

## Make one now

If the window has the button **Back Up Now**, the server can make a backup when you ask for it. It can take a while; you can stop waiting, and the server goes on. Without the button, the server's administrator makes them.

## Before a big step

Before **Remove Old Data**, the tools of **Database Maintenance**, **Family Balancer** when it deletes transfers, and **Hide Unused** in Fee Schedules, Open PMS looks for a backup. What such a step changes can't be brought back without one.

- **The server can make one:** it does so first, and the step begins when the backup is good.
- **It can't, and the last good backup is new enough:** Open PMS names its time and asks once for each window whether to go on. What was entered since then is not in it. If that is much, wait for the next backup.
- **There is no new good backup:** Open PMS asks each time, and going on without one is in the Audit Trail. Better: answer **No**, and have a backup made.

Remove Old Data keeps the Audit Trail of the last 12 months in any case.

## Restore

Whoever looks after the server puts a backup back there, not in Open PMS. The guide of the OpenPMS API server says how. Everybody closes Open PMS before that.

## Not in the backup

- **What still waits on a computer:** [X-rays and photos](x-rays-that-wait-on-a-computer.md) and punches that were made while the server was away. Whoever made them starts Open PMS on that computer and signs in, so that they are filed.
- **The images folder,** if it is on another computer than the database: it needs a backup of its own.

More: [what moves to the server](../specs/api-reads.md#9-what-else-needs-the-database).
