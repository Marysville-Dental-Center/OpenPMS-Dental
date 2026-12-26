# Set up patient forms and the Patient App

Choose how patients sign their forms, where signed documents are filed, which forms are due when, and what the Patient App does with
feedback, registration and the health history. The OpenPMS API keeps these settings and rules and applies them to every form and every
patient on their own device; the program shows them and changes them in **Setup > Forms and Notes > eForms**, beside the forms themselves.

## Before you start

- The computer has an OpenPMS API address ([set up the OpenPMS API](set-up-the-openpms-api.md)). Without one, Setup > Forms and Notes > eForms is the list
  of forms only, as before; with one, it has the tabs below.
- Saving needs the **Patient Services Setup** permission (Setup > Users and Security > Security). An upgrade gives it to every user group that has Setup.

## Change a setting

1. Open **Setup** > **Forms and Notes** > **eForms** and choose the tab: **Settings** for the forms, **Patient App** for what patients do on their own device.
2. Select a setting and click **Edit** (or double-click it). The window says the format, the limits and the default. A setting that names
   a record (an image category, a carrier, problems) offers the practice's own list; hidden records are marked.
3. Click **OK**, then **Save**. Changed settings are in bold until saved. If someone saved the same tab on another computer first, the save
   is refused: click **Reload** and make the change again.

![Setup > Forms and Notes > eForms, the Settings tab](../screenshots/howto-eforms-settings.png)

![Edit Setting on the problems listed as dental conditions](../screenshots/howto-eforms-edit-setting.png)

## Make a form due

The **Due Rules** tab lists when each form is due. The OpenPMS API asks a patient for every form a rule makes due.

1. Open **Setup** > **Forms and Notes** > **eForms** > **Due Rules** and click **Add** (or select a rule and click **Edit**).
2. Choose the **Form** and what it is **Due for**: every patient, appointments (of some types, or every visit), planned treatment (procedure
   code ranges, one a line, such as `D2740-D2799`), or joining a discount plan (any or some plans, plans whose members are never asked, and
   the date they joined on or after). Only the rows of the choice are shown.
3. Choose **How often** (once, each visit, or every so many days), the **Ages** (blank for no bound) and, with clinics, the **Clinic**.
   **Required before the visit** marks the form on the day's schedule and the check-in checklist.
4. To have staff follow up, tick **File a task for staff** under **When signed**: the task list, the priority, the text, and the answers the
   task names.
5. Click **OK**. **Up** and **Down** change the rules' order. A saved rule keeps its form and what makes it due; to change them, delete the
   rule and add another. If someone changed the rule on another computer first, the list is read again: make the change again.

![Setup > Forms and Notes > eForms, the Due Rules tab](../screenshots/howto-eforms-due-rules.png)

![Edit Due Rule for planned treatment](../screenshots/howto-eforms-edit-due-rule.png)

The **Forms** tab's **Due when** column sums up each form's rules.

![Setup > Forms and Notes > eForms, the Forms tab with Due when](../screenshots/howto-eforms-due-when.png)

## What you see

- **Settings tab:** the minor age (patients younger need a guardian's signature), whether a guardian may sign remotely, and the image
  category each kind of signed document is filed in.
- **Patient App tab:** visit feedback (which rating counts as positive, the task list for low ratings), registration (the placeholder
  carrier, how long a discount plan request stands), the health history (how dental anxiety is charted, which problems count as dental
  conditions) and the patient portal (how many days a portal invitation can be sent for, and how often the patient website looks for
  invitations to send).

  ![Setup > Forms and Notes > eForms, the Patient App tab](../screenshots/howto-eforms-patient-app.png)
- A setting **set elsewhere** shows its value and where to change it (for example, the image category flagged for treatment plans, in Setup >
  Definitions). Values the API fixes are not listed.
- A setting a newer server has and this version does not know is shown and left as it is. If the server does not offer a part, or has it
  turned off, the tab says so; the Forms tab always works.

## Fields only a minor's guardian sees

A form can have its own part for a minor's parent or guardian: their name, their relationship to the patient, anything only they answer.
Those fields show only when the patient is younger than the minor age on the day the form is filled. For an adult they are hidden, never
required, and saved empty.

1. Open **Setup** > **Forms and Notes** > **eForms**, open the form and double-click a field (or add one).
2. Under **Conditional Logic**, click **Pick** beside the parent field and choose **Patient is a minor**, the first in the list. It has no
   value to pick. Fields shown by another field's answer work as before. No field may be labelled `{PatientIsMinor}`, the condition's stored
   name.
3. For the guardian's name and relationship, use text fields and set **Used as** to **Signer's name** or **Signer's relationship**. It fills in
   the Reportable Name (`SignerName`, `SignerRelationship`), and typing either name there sets the choice. On the patient's own device these
   answers are the signer under the signature, so the guardian is not asked again.
4. Click **Save** in the field, then save the form.

![Edit TextBox: a guardian's name, used as the signer's name, shown only for a minor](../screenshots/howto-eforms-minor-field.png)

In the **Fill eForm** window the fields follow the patient's birth date on the form's date; **Change Pat** works it out again. A patient with
no birth date counts as an adult. The minor age is the **Settings** tab's minor age; without an OpenPMS API address, or while the API does
not answer, it is 18. Fill eForm does not ask who signs: the answers are saved with the form like any other.

Reference: [practice settings kept by the OpenPMS API](../specs/api-practice-settings.md), sections 2 to 5 (minors in the form: 4.1; due rules: 5).
