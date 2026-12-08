# Set up patient forms and the Patient App

Choose how patients sign their forms, where signed documents are filed, and what the Patient App does with feedback, registration and the
health history. The OpenPMS API keeps these settings and applies them to every form and every patient on their own device; the program
shows them and changes them in **Setup > eForms**, beside the forms themselves.

## Before you start

- The computer has an OpenPMS API address ([set up the OpenPMS API](set-up-the-openpms-api.md)). Without one, Setup > eForms is the list
  of forms only, as before; with one, it has the tabs below.
- Saving needs the **Patient Services Setup** permission (Setup > Security). An upgrade gives it to every user group that has Setup.

## Change a setting

1. Open **Setup** > **eForms** and choose the tab: **Settings** for the forms, **Patient App** for what patients do on their own device.
2. Select a setting and click **Edit** (or double-click it). The window says the format, the limits and the default. A setting that names
   a record (an image category, a carrier, problems) offers the practice's own list; hidden records are marked.
3. Click **OK**, then **Save**. Changed settings are in bold until saved. If someone saved the same tab on another computer first, the save
   is refused: click **Reload** and make the change again.

![Setup > eForms, the Settings tab](../screenshots/howto-eforms-settings.png)

![Edit Setting on the problems listed as dental conditions](../screenshots/howto-eforms-edit-setting.png)

## What you see

- **Settings tab:** the minor age (patients younger need a guardian's signature), whether a guardian may sign remotely, and the image
  category each kind of signed document is filed in.
- **Patient App tab:** visit feedback (which rating counts as positive, the task list for low ratings), registration (the placeholder
  carrier, how long a discount plan request stands) and the health history (how dental anxiety is charted, which problems count as dental
  conditions).

  ![Setup > eForms, the Patient App tab](../screenshots/howto-eforms-patient-app.png)
- A setting **set elsewhere** shows its value and where to change it (for example, the image category flagged for treatment plans, in Setup >
  Definitions). Values the API fixes are not listed.
- A setting a newer server has and this version does not know is shown and left as it is. If the server does not offer a part, or has it
  turned off, the tab says so; the Forms tab always works.

Reference: [practice settings kept by the OpenPMS API](../specs/api-practice-settings.md), sections 2 to 4.
