# Work leads and the follow-up inbox in the CRM

Keep track of everyone who calls or texts the practice: new callers and leads, their calls, texts, voicemail and notes, and what still needs
someone. The CRM's places and words follow the practice's CRM website, so it works the way staff already know. Its data is kept by the
practice's OpenPMS API.

![The CRM module's follow-up inbox](../screenshots/howto-crm-inbox.png)

## Before you start

- The server serves the communication part. If it does not, the CRM says so ([below](#when-the-crm-is-not-there)).
- You have the **Communication Contacts, Notes and Inbox** permission. **Patient Edit** is needed to create a chart from a contact,
  **Patient Edit** to link or unlink one, **Listen to Call Recordings** to play a call's recording, and **Commlog Edit** to change another
  user's note. Voicemail needs no permission of its own.

## Follow up on what came in

1. Click **Inbox** on the main toolbar, after the program links' buttons (its number is how many contacts are waiting, read again after
   everything you do in the CRM), or
   the **CRM** module: it opens on **Inbox**.
2. **On a call now** lists the calls going on (it shows only while there is one): **Open** the caller, or **Add and open** a new number.
3. **Needs attention** lists each contact with something to do; **Why** says what. A row turns amber, then red ("Overdue"), as it waits
   longer than the practice's two limits. Choose **Newest first** or **Waiting longest**, and narrow it by **Why** or **Assigned to**.
4. Select a row and use the strip above the list:
   - **Lead**, **Patient**, **Spam** or **Business** sorts the contact at once.
   - **Open** (or Enter, or a double-click) opens the contact.
   - **Mark handled** opens a line in the strip's place: write what was done ("left VM") and press **Done** (Enter). For a call that is only
     waiting for its note the button reads **Add note**. If a call or text came in after you looked, Open PMS says so; look again and press
     Done once more.
   - **Not a fit**: pick **Why...**, add a note if you like, and **Save**.
   - **Cancel** (or Esc) closes the line without saving and brings the strip back.
5. **Recently closed** lists each item closed in the last days, how it closed and by whom; **Reopen** puts the selected one back.

## Find a contact

![The Lead tab](../screenshots/howto-crm-leads.png)

1. Click **Lead**, **Patient**, **Not going ahead**, **Spam**, **Business** or **All** (All has a **Status** filter).
2. Search by name or at least three digits of the number; narrow by **Assigned**, **Reached**, **Booked**, **How they heard of us** or
   **Follow-up due**; choose **Sort by**; press **Filter** (or Enter). **Clear** shows the whole tab again.
3. Select a row and click **Open** at the right of the filters, above the list (or Enter, or a double-click). **Previous** and **Next** under the list page through it.
   Nothing found on a tab: **Search all contacts**; a whole number: **Add** it.
4. A new number: **Add a number** (the name is optional). A number that already has a contact opens it.
5. A column too narrow or too wide: drag its right edge in the header, or double-click the edge to fit what it holds. This works in every
   list of the CRM, as in every list of the program ([Resize a list's columns](resize-list-columns.md)); the widths stay while the module
   is open.

**Contact** (in **Calls**: **Caller**) is who it is: the contact, or the patient. **Caller ID** is the name the phone company sends with the call. The
two can differ, for example when someone calls from a family member's phone.

## Work a contact

![A contact: its header, History on the left and Details on the right](../screenshots/howto-crm-contact.png)

1. The header says who it is, its status, whether the office has reached them and whether they are booked.
2. Press a **Status** button to sort the contact at once. **Not going ahead** needs **Why not going ahead...** picked first. A patient's line
   offers its corrections ("It was already a patient", "Make them a Lead").
3. **Assigned to** with **Save**, and **Follow up** with **Set** or **Clear**, each save at once on their own.
4. **History**: write in the note box and **Save note** (on a call going on, or on the answered call that waits for its note, the note goes
   with that call and clears it from the inbox); **Put in inbox** saves the note and puts the contact in the inbox. Select an entry for
   **Add note** on a call or text, **Edit** a note (the earlier text is kept: **Earlier versions...**), **Play** a voicemail or recording.
   For the contact that collects calls with no caller ID, **Got their number?** moves a call to the caller's number.
5. **Details**: fill in the fields and **Save details**; only what you changed is saved. A field Open PMS or the API refuses is marked with
   the reason. Two contacts for one person: **Merge...**.

## Text a contact

![Send a text above a contact's History, with its texts as conversations](../screenshots/howto-crm-text.png)

You need **Text Message Send** to send and **Text Message View** to see texts. The OpenPMS API sends them through the practice's text
service and checks STOP replies, the chart's Text OK and quiet hours before anything goes.

1. In the contact, write in **Send a text** at the top of History (Enter starts a new line; in a larger window the
   box is larger). The counter says whether it goes as one text
   or as a picture message. Pick a **Template** to fill one in (a template with a patient's details needs a contact linked to a chart);
   with several texting lines, choose **From**.
2. **Picture...** adds a picture (JPEG, PNG, GIF or BMP); it is made smaller and its location data dropped before it goes. **Remove** takes
   it off.
3. Press **Send text** (Ctrl+Enter, or Alt+X). The line under the box says what happened. A text that cannot go keeps your words and says
   why; inside quiet hours the button reads **Send anyway**. If Open PMS did not hear back, look at History: pressing Send text again never
   sends the same text twice.
4. Where a text cannot go at all (they replied STOP, the chart says not OK to text, the number cannot take texts, texting is turned off
   for the practice), the reason takes the place of the box.
5. In History, texts close together are one conversation: who sent each, when, and whether it was delivered or not sent. Select a text
   with a picture and click **Picture** (or double-click it) to see it; for a contact linked to a chart, **Save to the chart's images**.
6. Someone asked by phone or at the desk not to be texted: **Asked not to be texted?**, write how they asked, **Record**. Only a START
   texted from their phone turns texts back on.

A reply from the inbox: **Open** a row there for a text and the keyboard is in the text box. The patient's **Communication** window has the
same Send a text, also for a patient with no contact yet (it texts the chart's mobile number). Where the program used to open its own text
window (the main toolbar's **Text**, the appointment's **Send Text** and **Send Confirmation Text**, Edit Appointment's **Text**), it now
opens the patient's Communication window with Send a text.

## Add the contact to Open PMS

![Add to Open PMS checks for an existing chart first](../screenshots/howto-crm-add-to-open-pms.png)

1. In a new number's or a lead's contact, click **Add to Open PMS...** (only new numbers and leads are added).
2. The window shows what the new chart will carry, then the charts that may already be them (the same number, name or email). If one is
   them, select it and click **Link to this chart**; another chart: **Other patient...**.
3. Otherwise click **Create a new chart**: it is made from the contact's details, so nothing is typed again, and it opens. Fill in the
   first and last name under Details first.

The patient's calls and texts are then in **Communication**, on the Family and Chart modules' toolbars, beside the patient's commlog.

## Change the practice's CRM settings

All of the CRM's setup is in **Setup** > **CRM** (Setup permission):

![Setup > CRM: the refresh settings and the communication settings the OpenPMS API keeps](../screenshots/howto-crm-setup.png)

1. At the top, how often the inbox refreshes on this program (60 seconds by default), and after how many idle minutes a computer stops
   refreshing (10 by default), so an unattended computer lets its OpenPMS API session end.
2. Below, the **communication settings the OpenPMS API keeps** for every workstation and the practice's website: when an inbox row turns
   amber and red (15 and 60 minutes by default), the practice's list of how people heard of it, the users left out of the CRM, and the
   practice's unsubscribe page, which recall and confirmation e-mails need ([Set up e-mail through the OpenPMS API](set-up-email-through-the-openpms-api.md#recall-and-confirmation-e-mails-the-unsubscribe-page)). Select a setting and click **Edit...**; changed ones are in bold.
   A color stands beside its code: type the code (`#1f4e79`) or click **Pick color...**. A setting in gray that says "Changing it needs the permission ..." can only be read. When the API does not answer, the
   window says so and **Reload** asks again.
3. Click **Save**: each value goes to its owner (the refresh settings to the practice's settings, the communication settings to the
   OpenPMS API's own, for which it checks a permission of its own).

## When the CRM is not there

The **CRM** module, the toolbar's **Inbox**, **Communication** and **Setup** > **CRM** are always
there. While its lists are on the way the module says **Loading...**, as the other modules do. If the API is not answering, the module says why
and keeps trying: the CRM shows as soon as there is an answer (**Refresh**, at the top right, asks at once). If the server does not offer the CRM, the
module says so. A practice that has only the basic modules (**Setup** > **Advanced Setup** > **Show Features** > **Basic Modules Only**) has no CRM. Without the Communication Contacts permission, a click says the permission is needed.

If the banner says **"The connection to the OpenPMS API timed out; it reconnects when you use the program."**, the API session ran out
(after 12 hours, or after the practice's log-off-after-inactivity while nobody used the computer). Just keep working: the program opens a
new session for you at your next key press or mouse move, and the CRM is back within one refresh, with its windows and drafts kept. No
restart is needed. Only **"The OpenPMS API session has ended. Log off and sign in again."** (the session was ended on purpose, for example
by an administrator) still needs a log off and a new sign-in.

Reference: [the CRM](../specs/crm.md), sections 11, 12 and 14; [where UI elements go](../specs/ui-organization.md), 4.3.
