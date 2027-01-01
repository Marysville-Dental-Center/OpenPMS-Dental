# Call a number from any window

On a workstation whose softphone is on ([Turn on the softphone](turn-on-the-softphone.md)), every window that shows a phone number to call
gets a **Call** control: a click places the call through the softphone. With the softphone off, the windows look and work as before.

## Call

- **A phone field** (Edit Patient, Edit Carrier, Insurance Plan, Edit Referral, Edit Pharmacy, ...): click the handset at the field's right
  end, or press **Ctrl+Enter** in the field. The tool tip names the number.
- **A grid of one record** (the Family module's patient information, the appointment window): the handset at the end of a phone row.
- **A list** (Select Patient, the recall, confirmation and ASAP lists, the Unscheduled List, the carriers, pharmacies, labs, ...):
  right-click the row (or select it and press the menu key or **Shift+F10**) and choose **Call Home ...**, **Call Wireless ...**: one item
  for each of the patient's numbers, the preferred one first.
- **An appointment** on the schedule: right-click it; its menu has the patient's numbers.
- **The CRM:** the contact window's **Call** button; a right click on its number or its other numbers ("Also: ...") or on a row of the
  inbox, the contact tabs, Calls and Voicemail.

![A patient's phone fields with the call button](../screenshots/howto-click-to-call-field.png)
![A row's menu in the recall list](../screenshots/howto-click-to-call-menu.png)

The softphone window comes forward with the call ringing; **Hang up** ends it. There is no confirmation: the number is shown before the
click.

## Good to know

- **Not connected:** when the softphone is on but not registered with the phone system, the controls are greyed, and their tool tip says
  so. **Phone** in the main menu shows why.
- **Extensions:** a number stored with an extension ("(555)555-0147 x12") is dialled without it; once the call is connected, the softphone
  window shows "Extension 12" and **Send ext.** sends it as tones.
- **A call already up:** a click places no second call; the softphone window shows the new number and asks to end or hold the current call
  first.
- **Dial prefix:** when the phone system needs digits before an outside number (such as 9), set them in **Setup** > **Manage** > **Softphone**,
  **Dial prefix** (kept for the workstation in the OpenPMS API, so it needs the API; changing it needs the Setup or Phone Extension
  permission; for a workstation the API has no softphone record for yet, saving the prefix creates it). Numbers starting with + and internal extensions are dialled without it. While the API can't be reached, numbers are dialled as stored.
- A number that is not a phone number ("call after 5", two numbers in one field) gets no call: the control says "There is no number to
  call."
- Nothing is written to the commlog; the call log is the phone system's.

The design is [click-to-call.md](../specs/click-to-call.md); the pictures come from the click to call gallery (`ClickToCallGallery`,
[how screenshots are made](../screenshots/README.md)).
