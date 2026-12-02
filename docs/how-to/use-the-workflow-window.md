# See and set up the practice's workflow

See which automated jobs the practice's OpenPMS API runs (appointment reminders, recalls, follow-ups, staff lists), turn them on or off,
change their settings, preview what they would send, and see what they did and what failed. Open it from **Setup** > **Manage** >
**Workflow**, there on every computer set up for the OpenPMS API ([set up the OpenPMS API](set-up-the-openpms-api.md)). When the API
cannot show workflow (its server does not offer it, it is not answering, your user has no permission, or your session ended), the window
says "Workflow isn't available", why, and what to do; once that is fixed, click **Refresh** to show the tabs.

![Setup > Manage > Workflow, the Jobs tab](../screenshots/howto-workflow-jobs.png)

## Before you start

- Everyone sees the **Alerts** and **Settings** tabs. Jobs, templates and runs need the **Workflow Setup** permission; a patient's history
  needs Workflow Setup or **Family Module**. Changing a job's acting user needs **Security Admin**.
- The **Workflow alerts (n)** button at the end of the main toolbar counts the open alerts; click it to open the Alerts tab. It shows
  only while the program checks for alerts (Setup > Preferences > Main Window, "Check alerts every", above 0); the menu item works either way.

## Turn a job on or off, or change it

1. Open **Setup** > **Manage** > **Workflow**. The **Jobs** tab lists each job with its kind, whether it is on, its state and its last and next run.
2. To add one, click **Add** and pick its kind. A new job is saved **off**.
3. Select a job and click **Edit**. The form shows the job's name, when it starts acting, its trigger (a schedule in the practice's time
   zone, or events) and its **Settings**, drawn from what the API says that kind of job takes. A setting this version does not know is
   shown greyed and kept as it is. Lists of steps (a follow-up sequence, the quiet hours) have **Edit...**.
4. Click **Preview** to see what the job would send now, to whom, with which template, or why it would skip someone. Nothing is sent.
5. Click **Turn on** (or **Turn off**). **Run now** starts a run at once, under the same rules as a scheduled one.

![A job's form](../screenshots/howto-workflow-job-form.png)

## Other tabs

- **Templates:** the message texts the jobs use; **Preview** renders one with sample values.
- **Settings:** the staff task filed for an alert nobody acknowledged, the **quiet hours** (8 PM to 8 AM for texts until changed; per clinic
  when clinics are on) and **sending** (the switch that stops every outgoing workflow message). A part the server does not offer yet says so.
- **Runs:** recent runs and their counts; **Items** lists what a run did for each patient; **Cancel run** stops one in progress.
- **History:** everything workflow did for one patient. Also from the Family module: right-click the patient grid, **Workflow history**.
- **Alerts:** what failed and what to do. With Workflow Setup, **Acknowledge** or **Resolve** one: it closes for everyone.

Reference: [the program's API mode](../specs/openpms-api-mode.md), sections 3.7 and 3.7.1; [API-2](../port-notes/API-2.md).
