# Collect the crash reports of all computers in one folder

When Open PMS closes by a fault or stops answering, it writes a crash report on that computer. Give the practice one folder, and every computer also puts a
copy there, so that whoever looks after the program finds them all in one place.

## Make the folder

1. On a computer that is always on, make a folder of its own and share it on the network.
2. Give the Windows users of the practice these rights, for the share and for the folder:

   | | Right |
   |---|---|
   | Share | Change (to write). Reading is limited by the folder's rights |
   | Folder (Security > Advanced, "This folder only") | **Create files / write data**. Nothing else is needed |
   | Whoever reads the reports | Read, and Delete if they clear the folder |

   The program only ever makes new files there. It doesn't list the folder, and doesn't open, change or delete what is in it. With more rights it works too;
   then everybody can read the reports of every computer.

## Set it

1. **Setup** > **Advanced Setup** > **Data Paths** (needs the Setup permission).
2. In **Folder for crash reports** enter the network path, such as `\\server\share\crashes`, or click **Browse**. A drive letter becomes its network path.
3. Click **Save**. The program looks whether the folder is there and takes a file, for at most 15 seconds.

The other computers know it at once when they are signed in, else at the next sign-in. To stop, empty the box and save.

If the window says that the OpenPMS API doesn't know this setting yet, everything else in it is saved: set the folder after the server's next update.

## What is in a report

- The kind of fault, where in the program it happened, what the program did last (windows by the names of the program's parts, patients by number), and the last
  lines of the OpenPmsApi log: operations and their results.
- **No patient names.** Where a message could quote one, the copy leaves it out and names the full report, which stays on that computer in
  `%LOCALAPPDATA%\OpenPMS-Dental\CrashReports`.
- Each file is named `crash-<computer>-<date>-<time>-<process>.txt`.

A folder that can't be reached keeps nobody waiting: the copies wait on the computer, the newest 50, and go at the next report, start or sign-in. Nobody deletes the files in the
practice's folder but you.

A program that Windows ended because it did not answer is reported at its next start. It can't say where in the program it stood. A computer that lost its power leaves no report.

Reference: [the design](../specs/crash-report-folder.md).
