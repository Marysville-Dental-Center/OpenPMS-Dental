# See and set up the practice's workflow

See which automated jobs the practice's OpenPMS API runs (appointment reminders, recalls, follow-ups, staff lists), what they did and what
failed, and set them up: turn them on or off, change their settings, preview what they would send. Workflow has two windows:

- **Every day:** the **Workflow** button in the **Manage** module's **Daily** group: **Runs** and a patient's **History**.
- **Alerts:** the API's alerts are in the main menu's **Alerts** window, with the program's own (below).
- **Setup:** **Setup** > **Manage** > **Workflow**: **Jobs**, **Templates** and **Settings**.

When the API cannot show workflow (its server does not offer it, it is not answering, your user has no permission, or your session
ended), the window says "Workflow isn't available", why, and what to do; once that is fixed, click **Refresh** to show the tabs.

![Workflow Setup (Setup > Manage > Workflow), the Jobs tab](../screenshots/howto-workflow-jobs.png)

## Before you start

- Everyone sees the workflow alerts and the **Settings** tab. Jobs, templates and runs need the **Workflow Setup** permission; a patient's
  history needs Workflow Setup or **Family Module**. Without the permission a line at the bottom of Workflow Setup names it. Changing a job's acting user needs **Security Admin**.
- **Alerts (n)** in the main menu counts your unread program alerts plus the API's open workflow alerts (the same for everyone), read as
  often as the program checks for alerts (Setup > Preferences > Main Window - General > Miscellaneous, "Check alert interval in
  seconds"). It shows **(2?)** when the API's alerts cannot be read; the Alerts window says why.

## See what failed

1. Click **Alerts (n)** in the main menu. The **Alerts** window lists the program's alerts, then the workflow alerts; **From** says which.
   A workflow alert stays listed until it is resolved; **Read** says **Ack** once someone acknowledged it.
2. Select a workflow alert: its detail (what failed, when, how often, who acknowledged it) shows under the list.
3. **Open** goes where it points: a failed claim delivery opens **Claims to Send** on **Failed**, a payer opens **Edit Payer**, a job's
   run opens **Workflow** on **Runs** with the run selected, a job opens it in **Workflow Setup**. Finance, billing or late charges that
   did not get to their end open in [Charges Not Finished](run-billing-charges-through-the-openpms-api.md#finance-billing-and-late-charges-that-are-not-finished).
4. With Workflow Setup, **Acknowledge** (or **Mark Read**) or **Resolve** it, with a note if you like: it changes for everyone. **Delete**
   is for the program's alerts only.

![The Alerts window with program and workflow alerts](../screenshots/howto-alerts-window.png)

## Work through the work list

The Alerts window is also the practice's one work list: everything of the claims and the clearinghouse that needs a person is a workflow
alert there, and it leaves the list by itself once its cause clears (the claim sent, the mailing mailed, the ERA posted, the claim paid).

1. Click **Alerts (n)** in the main menu. **For** names the provider or user an entry waits for; it is blank when anyone may act.
2. Pick a tab to see one kind of work: **Claims**, **Patients and appointments**, **Setup** or **Jobs and system**; **All** (selected when
   the window opens) lists everything. Each tab counts its open alerts; an acknowledged one is listed but not counted. An alert is on the
   tab of the window its **Open** opens.
3. Tick **Mine** (under **Resolve**) to list only the entries for you or for the provider you are linked to (your user's provider), on
   every tab. Untick it to see everything again.
4. Select an entry and click **Open**. The line under it names where it goes:
   - a held or failed claim: **Claims to Send** on that claim (in **Held** or **Failed**); send or retry it there;
   - a mailing to print: **Claims to Send** on **To mail**, the mailing selected; print it there, with the others if you like;
   - an unpaid claim: its follow-up task, or **Edit Claim**;
   - a claim that stays on hold, so that nothing sends it: **Edit Claim**; send it from there, or save it with the status it should have;
   - an ERA not posted: the ERA's window;
   - a procedure waiting for its provider's attachments: **Attachments for the Claim**, where anyone may pick the images and type a
     draft, and the procedure's provider clicks **Complete**
     ([Attachments chosen when the procedure is completed](send-claims-through-the-openpms-api.md#attachments-chosen-when-the-procedure-is-completed));
   - an appointment: **Edit Appointment**, with its patient selected;
   - a patient: the patient's **Account**;
   - a medical lab with another name or birth date than its chart: **Medical Lab Edit**, which shows whom the laboratory's message is for;
   - a supply that is low or expires, or a change of supplies that stopped half way: **Supply Inventory** on that supply. For a change that stopped, do what the alert says: count the supplies it
     names, or enter again what is missing;
   - a setting to fix: its setup window, on the page or record the alert names (for example **Preferences**, **Account - General** for
     the aging time, **Edit Clearinghouse**, **Edit Carrier**, **Front Desk Devices** on **PINs**, **Definitions** on **Payment Types**).
     Each opens only if you may open it from its menu; an alert whose record was deleted says so.
5. Do the work in that window. The entry goes from the list at the next read (reopen the window to see it gone). The details under the
   list keep the alert's lines as the API wrote them.

![The Alerts window's Setup tab, the aging alert selected, Open naming Preferences, Account - General](../screenshots/howto-alerts-tabs.png)

**Claims to Send** stays the place for work on many claims at once (several mailings printed together, a payer's held claims sent one
after another); the work list leads there.

## See what ran

1. In the **Manage** module, click **Workflow**.
2. **Runs** lists recent runs and their counts; **Items** shows what a run did for each patient; **Cancel run** stops one in progress.
3. **History** shows everything workflow did for one patient. Also from the Family module: right-click the patient grid, **Workflow
   history**.

## Answer a payer's site that needs a person

When the OpenPMS API reaches a payer through the payer's website and the site needs a person (a one-time code it did not receive itself,
new terms to accept, a sign-in that stopped working), a workflow alert says so in the **Alerts** window, and the work that depends on it waits. You need
the **Claim Send** permission.

1. Click **Alerts (n)** in the main menu, select the alert and click **Open**. **Payer Site Needs a Person** shows
   the payer, what the site asks for, how much work waits on it and when the request expires.
2. Answer it one of three ways:
   - **What the site asked for**: type the code (it is hidden as you type and never kept) and click **Send**.
   - **Done on the site**: you did what the site needed on the payer's website yourself.
   - **Dismiss...**: nobody can answer it; the work goes another way (fax or mail) or is tried later. You are asked first.
3. The alert closes by itself once the work goes on. A request someone else already answered, or that expired, says so and closes.

![Payer Site Needs a Person, asking for a code](../screenshots/howto-workflow-intervention.png)

The design and the reference: [clearinghouse-followups.md](../specs/clearinghouse-followups.md#6-ch-intervene-a-payers-site-needs-a-person),
[port note CH-INTERVENE](../port-notes/CH-INTERVENE.md).

## Turn a job on or off, or change it

1. Open **Setup** > **Manage** > **Workflow**. The **Jobs** tab lists each job with its kind, whether it is on, its state and its last and next run.
2. To add one, click **Add** and pick its kind. A new job is saved **off**.
3. Select a job and click **Edit**. The form shows the job's name, when it starts acting, its trigger (a schedule in the practice's time
   zone, or events) and its **Settings**, drawn from what the API says that kind of job takes. A setting this version does not know is
   shown greyed and kept as it is. A list has **Edit...** when the API says what one of its rows holds. Where it doesn't say that of a
   follow-up sequence's **Steps**, they are shown as text and stay as they are. A new sequence then has the API's own steps, and a step
   that files a task has no task list: leave such a job off.
4. Click **Preview** to see what the job would send now, to whom, with which template, or why it would skip someone. Nothing is sent.
   Not every kind of job has a preview; where it has none, the button is grey.
5. Click **Turn on** (or **Turn off**). **Run now** starts a run at once, under the same rules as a scheduled one. **Last run** shows by
   itself how it goes; what it did is in the Manage module's **Workflow**, on **Runs**.

![A job's form](../screenshots/howto-workflow-job-form.png)

### The insurance check runs at the practice's times

The insurance check (batch insurance verification) has no schedule of its own: it runs daily at the **Ins Verify Batch** times of
**Setup** > **Advanced Setup** > **Scheduled Processes**. Its form shows those times read only, with **Scheduled Processes...** to change
them (that needs the **Setup** permission; anyone may look); Workflow Setup turns it on or off and **Run now** runs it at once. With no Ins Verify Batch time set it runs only with Run now, and a
workflow alert in the **Alerts** window says the time is missing until one is added. Scheduled Processes says which times the API uses and
shows the job's last run beside them; **Create Adjustments** and **Change Ins History** are greyed there while the API does not do them.

![Scheduled Processes with the OpenPMS API running Ins Verify Batch and Recall Sync](../screenshots/howto-scheduled-processes-openpms-api.png)

When the OpenPMS API also reads the payer's history and frequency limits, the insurance check does it before each visit: Edit
Appointment has **Read Payer History** to ask again now, the Appointments module marks a visit where the patient owes ("$"), and the
**Alerts** window lists it with **Open** to the Treatment Plan ([know what the payer allows before a visit](know-what-the-payer-allows-before-a-visit.md)).

### Recall Sync runs in the OpenPMS API

The OpenPMS API keeps every patient's recalls: it adds and recalculates them after each completed procedure or appointment change, and its
**Recall Sync** job goes over every patient daily at the **Recall Sync** times of **Scheduled Processes**, which says so and shows the job's
last run (Workflow Setup turns it on or off; its form shows those times read only, as the insurance check's). To run it now:

1. Open **Setup** > **Appointments** > **Recall Types**.
2. Click **Sync**. The line beside it follows the run ("Recall Sync: 1,250 of 5,000 patients (25%), ..."); you can close the window, the run
   goes on. A run already going (from another computer, or the scheduled one) is followed, not started again.

**Automatically switch between the Prophy and Perio recall** is a setting of the API, saved when you click it. When the API cannot be used,
Sync and that box are greyed and recalls cannot be changed until it can; procedures and appointments are still saved, and their recalls
follow at the next Recall Sync.

![Recall Types following a Recall Sync run](../screenshots/howto-recall-types-sync.png)

**Claim Snapshots** and the **HIE Export** jobs (one per HIE setting, made by the API) also take their times from the program: the claim
snapshot run time in **Setup** > **Preferences** > **Family - General**, and each setting's export time in **Setup** > **Advanced Setup** >
**HIE**. Their forms show the time read only, with **Preferences...** or **HIE Setup...**; **New** does not offer HIE Export. See
[Take claim snapshots and export CCDs to the HIE](take-claim-snapshots-and-export-to-the-hie.md).

## The other setup tabs

- **Templates:** the message texts the jobs use; **Preview** renders one with sample values.
- **Settings:** the staff task filed for an alert nobody acknowledged, the **quiet hours** (8 PM to 8 AM for texts until changed; per clinic
  when clinics are on) and **sending** (the switch that stops every outgoing workflow message). A part the server does not offer yet says so.

Reference: [the program's API mode](../specs/openpms-api-mode.md), sections 3.7 and 3.7.1; [where UI elements go](../specs/ui-organization.md),
4.2; [API-2](../port-notes/API-2.md), [UI-ORG-1](../port-notes/UI-ORG-1.md), [ALERTS-ONE](../port-notes/ALERTS-ONE.md)
([consistency-fixes.md](../specs/consistency-fixes.md) section 4), [INSCHECK-TIME](../port-notes/INSCHECK-TIME.md) (section 3),
[SP-RECALL](../port-notes/SP-RECALL.md) ([scheduled-processes-api.md](../specs/scheduled-processes-api.md) sections 3 and 6).
