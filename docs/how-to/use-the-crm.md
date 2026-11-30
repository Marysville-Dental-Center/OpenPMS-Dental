# Work leads and the follow-up inbox in the CRM

Keep track of everyone who calls or texts the practice: new callers and leads, their calls, voicemail and notes, and what still needs
someone. The CRM's data is kept by the practice's OpenPMS API, not in the program's database.

![The CRM module's follow-up inbox](../screenshots/howto-crm-inbox.png)

## Before you start

- The computer has the OpenPMS API set up ([set up the OpenPMS API](set-up-the-openpms-api.md)) and the server serves the communication
  part. Without it the CRM is not shown at all.
- You have the **Communication Contacts, Notes and Inbox** permission. **Patient Create** is needed for Make patient, **Patient Edit** for
  Link and Unlink, **Listen to Call Recordings** to play a call's recording, and **Commlog Edit** to change another user's note. Voicemail
  needs no permission of its own.

## Follow up on what came in

1. Click **Inbox** on the main toolbar (its number is how many contacts are waiting), or the **CRM** module and its **Inbox** tab.
2. Each row is a contact with something to do: a missed call, a voicemail, a new number, a follow-up that is due. **Why** says what.
3. Double-click a row to open the contact, call them back, then click **Handled...** and say what you did. If someone else's call or text
   came in after you looked, Open PMS asks you to look again first.
4. A lead that will not come in: **Not a fit...**, with the reason. A mistake: show **Closed in the last** days and click **Reopen**.

## Work a contact

![A contact with its timeline](../screenshots/howto-crm-contact.png)

1. Open a contact from the **Contacts** tab (search by name, or at least three digits of the number) or from the inbox.
2. Fill in the card (name, e-mail, address, how they heard of the practice), choose who it is **Assigned to** and when to **Follow up
   on**, and click **Save**. Only what you changed is saved; if someone changed the contact meanwhile, Open PMS says so and nothing is
   overwritten.
3. **Sort as** a lead, a patient, spam or a business, and click **Sort**. Lost asks for the reason.
4. The **Timeline** shows every call, voicemail, text, note and change, newest first. **Add note** adds a note (to the selected call, if
   you like); **Edit note** keeps the earlier text as a version. **Play** plays a voicemail or a call's recording.
5. Two contacts for one person: **Merge...** the other one into this one.

## Make the lead a patient

![Make patient checks for an existing chart first](../screenshots/howto-crm-make-patient.png)

1. In the contact, click **Make patient** (or **Link to patient** when they already have a chart).
2. Look at the charts listed: they have the same number, name or e-mail. If one is the person, select it and click **Link**; another
   chart: **Other patient...**.
3. Otherwise click **Make new patient**: the chart is made from the contact's details, so nothing is typed again, and it opens.

The patient's calls and texts are then in **Communication**, on the Family and Chart modules' toolbars, beside the patient's commlog.

## Change how often the CRM refreshes

**Setup** > **CRM** (Setup permission): how often the inbox count refreshes (60 seconds by default), and after how many idle minutes a
computer stops refreshing (10 by default), so an unattended computer lets its OpenPMS API session end.

Reference: [the CRM](../specs/crm.md), section 11.
