# Take claim snapshots and export CCDs to the HIE

Two jobs Open Dental's service did are done by the practice's OpenPMS API: claim snapshots at a set time of day, and the export of
patients' summaries of care (CCDs) to a health information exchange (HIE). You set them in Open PMS; the API runs them.

## Claim snapshots

A claim snapshot records a claim's procedures and estimates as they were, for reports. Snapshots are taken when a claim is created, when
an insurance payment is received, or once a day at a set time.

![The Claim Snapshot group in Preferences with snapshots enabled at a set time and the OpenPMS API's last run](../screenshots/howto-claim-snapshot.png)

1. Open **Setup** > **Preferences** > **Family - General** (the same group is under **Enterprise** > **Family**).
2. In **Claim Snapshot**, tick **Claim Snapshot Enabled**.
3. Choose the **Claim Snapshot Trigger**. **Service - Specific Time** takes them every day at the **Service Run Time**: the OpenPMS API
   does this, and the line under the time shows its last run.
4. Click **Save**.

The other two triggers are taken by Open PMS itself as the claim or payment is saved; the run time is then not used.

## HIE export

Open PMS queues a patient's summary of care for the HIE as their chart changes; once a day the queued summaries are written as CCD files
into a folder the HIE collects from.

![HIE Setup with the export enabled for Medicaid patients, a shared folder, the export time and the line on the OpenPMS API's export](../screenshots/howto-hie-setup.png)

1. Open **Setup** > **Advanced Setup** > **HIE**. With clinics, choose the clinic first; each clinic has its own setting.
2. Tick **Is Enabled**, and **Is Medicaid Only** to export only patients with a Medicaid plan of their own.
3. In **Export CCD Path**, type the folder as a share, for example `\\files.example.com\HieExport`. **The folder must be a share the
   OpenPMS API's server can write to**: the API writes the files, not this computer, so a folder on a workstation's own drive does not work.
4. Set **Export CCD Time of Day**. The API writes the CCDs every 5 minutes for an hour from that time.
5. Click **Save**. Open PMS asks the API whether it can use the folder; if it cannot, the message says why, and you can fix the folder or
   save anyway.

## See the jobs

Both are jobs in **Setup** > **Manage** > **Workflow** (Workflow Setup): **Claim Snapshots** and one **HIE Export** job per setting, with
their last runs. Their times are set here, not there: a job's form shows its time read only with **Preferences...** or **HIE Setup...**.
See [See and set up the practice's workflow](use-the-workflow-window.md) and [the design](../specs/od-service-jobs-api.md#4-data-jobs-claim-snapshots-the-hie-export-the-itrans-carrier-list).
