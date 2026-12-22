# Record a visit

At a consultation you can listen instead of typing: Open PMS records what is said, a computer of the practice writes it out, and you get a note
to check for the visit's group note. The patient agrees first, everyone in the room is asked, and the recording is deleted once the note is saved.

It is there when the practice has turned it on ([Set up dictation](set-up-dictation.md#8-turn-on-recorded-visits)), for the appointment types it chose. You
need the **Dictate** permission.

## Record

1. Open today's appointment and press **Record Visit** (or, in the Chart, the menu of **Print**, **Record Visit...**).

   ![Edit Appointment with Record Visit under Visit Summary](../screenshots/howto-visit-appointment.png)

2. The first time, read the practice's text with the patient and press **Agreed** or **Declined**. **Not Now** saves no answer and records nothing. The answer is
   asked again only when the practice changes its text.

   ![The practice's consent text with Agreed, Declined and Not Now](../screenshots/howto-visit-consent.png)

3. The recording starts. **Read the announcement aloud**, so it is on the recording, and ask everyone in the room, also whoever came with the patient. Then press
   **Yes, Everyone Agreed** or **No, Stop and Delete**. With No, or without an answer in the time shown, the recording is deleted; nothing of it was sent anywhere.

   ![The announcement to read aloud, and Did everyone agree?](../screenshots/howto-visit-agree.png)

4. Go on with the visit. The window can be closed: a **red bar** stands on every window of Open PMS on this computer until the recording stops, with the patient, the time,
   **Pause** and **Stop**. Click the bar to open the window again.

   ![The red bar across the main window](../screenshots/howto-visit-bar.png)

5. Press **Stop** when you are done. **Stop and Delete**, in the window, keeps nothing.

After a pause, say the line shown ("We're recording again"). Dictating a note, or charting perio or an exam by voice, pauses the visit and lets it go on afterwards.

**It also stops or pauses by itself:**

- It stops when the appointment is set complete or moved, at the practice's time limit (you are told 5 minutes before), and when you log off. A recording not sent yet is offered
  when you sign in again.
- When another patient is opened, you are asked whether to stop; without an answer it is paused. **Keep Recording** goes on.
- It is paused while the computer is locked or asleep, until you press **Resume**, and when a window cannot show the red bar: the bar and the window say which. Before everyone
  agreed it is deleted instead; start again and read the announcement from the beginning.
- When Open PMS is open twice on the computer, the other one has the red bar too, and does not dictate or record until the visit is stopped where it was started.
- When the patient declines at the front desk meanwhile, the recording is deleted.

## Check the note

A few minutes later the note is in **Dictations** on the main toolbar, as "Recorded visit" with the day it was recorded. **Review Note**, right after Stop, opens the same window; if it names a window to finish
first (Edit Appointment), do that and press it again.

![The note's sections with their ticks, a sentence to check, and what was said](../screenshots/howto-visit-review.png)

1. Read each section and correct it. Click in a sentence to see the words it rests on under **What was said**. A sentence that was not found in the conversation is marked, and listed
   under **To Check**.
2. Tick each section, or press **Leave Out**. **Tick What Is Not Marked** ticks the rest at once; a section with a marked sentence asks when you tick it.
3. Press **Add to Note**. The visit's group note opens with the text, that of the day it was recorded, also when it was sent later. Save it. Only then are the recording and its text deleted.

**The Note's Own Questions** are what the note leaves open; answer them in the note, or not. Codes, teeth and amounts in the text are words only: chart them as always.

If nothing is charted for the visit, there is no group note yet: chart what was done and press **Add to Note** again, or press **Copy Text**. The same goes when only the patient's other
appointment of that day has something charted: its note is not used.

## Change the patient's answer

At the foot of the patient's **Medical** window is their last answer, with when and who asked. **Record a New Answer** asks again. A patient who declined is not recorded until a new
answer is saved there.

![Medical with the consent line and Record a New Answer](../screenshots/howto-visit-medical.png)

Reference: [the design](../specs/scribe-orders-documents-visits.md), section 3, and [the port note](../port-notes/SCRIBE-8.md).
