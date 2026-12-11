# See and set up the practice's workflow

See which automated jobs the practice's OpenPMS API runs (appointment reminders, recalls, follow-ups, staff lists), what they did and what
failed, and set them up: turn them on or off, change their settings, preview what they would send. Workflow has two windows, there on every
computer set up for the OpenPMS API ([set up the OpenPMS API](set-up-the-openpms-api.md)):

- **Every day:** the **Workflow** button in the **Manage** module's **Daily** group: **Alerts**, **Runs** and a patient's **History**.
- **Setup:** **Setup** > **Manage** > **Workflow**: **Jobs**, **Templates** and **Settings**.

When the API cannot show workflow (its server does not offer it, it is not answering, your user has no permission, or your session
ended), the window says "Workflow isn't available", why, and what to do; once that is fixed, click **Refresh** to show the tabs.

![Workflow Setup (Setup > Manage > Workflow), the Jobs tab](../screenshots/howto-workflow-jobs.png)

## Before you start

- Everyone sees the **Alerts** and **Settings** tabs. Jobs, templates and runs need the **Workflow Setup** permission; a patient's history
  needs Workflow Setup or **Family Module**. Changing a job's acting user needs **Security Admin**.
- The **Workflow alerts (n)** button on the main toolbar, after the program links' buttons and beside the CRM's **Inbox**, counts the open
  alerts; click it to open the daily window on **Alerts**. It is there while the program checks for alerts (Setup > Preferences > Main
  Window, "Check alerts every", above 0) and shows **(?)** until the first count comes back, or when the API cannot be asked (its tool tip
  says why).

## See what failed and what ran

1. In the **Manage** module, click **Workflow** (or click **Workflow alerts** on the toolbar).
2. **Alerts** lists what failed and what to do. With Workflow Setup, **Acknowledge** or **Resolve** one: it closes for everyone. **Open
   job** opens the job it names.
3. **Runs** lists recent runs and their counts; **Items** shows what a run did for each patient; **Cancel run** stops one in progress.
4. **History** shows everything workflow did for one patient. Also from the Family module: right-click the patient grid, **Workflow
   history**.

## Answer a payer's site that needs a person

When the OpenPMS API reaches a payer through the payer's website and the site needs a person (a one-time code it did not receive itself,
new terms to accept, a sign-in that stopped working), an alert says so on **Alerts**, and the work that depends on it waits. You need
the **Claim Send** permission.

1. On **Alerts**, select the alert and click **Respond...** (it is enabled only for such an alert). **Payer Site Needs a Person** shows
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
   shown greyed and kept as it is. Lists of steps (a follow-up sequence, the quiet hours) have **Edit...**.
4. Click **Preview** to see what the job would send now, to whom, with which template, or why it would skip someone. Nothing is sent.
5. Click **Turn on** (or **Turn off**). **Run now** starts a run at once, under the same rules as a scheduled one.

![A job's form](../screenshots/howto-workflow-job-form.png)

## The other setup tabs

- **Templates:** the message texts the jobs use; **Preview** renders one with sample values.
- **Settings:** the staff task filed for an alert nobody acknowledged, the **quiet hours** (8 PM to 8 AM for texts until changed; per clinic
  when clinics are on) and **sending** (the switch that stops every outgoing workflow message). A part the server does not offer yet says so.

Reference: [the program's API mode](../specs/openpms-api-mode.md), sections 3.7 and 3.7.1; [where UI elements go](../specs/ui-organization.md),
4.2; [API-2](../port-notes/API-2.md), [UI-ORG-1](../port-notes/UI-ORG-1.md).
