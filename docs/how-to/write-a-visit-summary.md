# Write a visit summary for the patient

A page in plain language to take home: what was done, what comes next, the next appointment, and how to look after it.

It needs drafts turned on for the practice ([Set up dictation](set-up-dictation.md#6-turn-on-drafts)) and, for you, the **Dictate** and **Chart Module** permissions.

If the button is grey and says **Needs a newer OpenPMS API**, the practice's OpenPMS API has to be updated first: an older one does not say which part of a summary is general advice.

1. Set the visit's procedures complete. In the Chart, open the menu of **Print** and choose **Visit Summary...**, or press **Visit Summary** in Edit Appointment.
2. Check the visit's day and what it is written from, and press **Write**. Each visit has a window of its own; its title says the day.
3. Read it and correct it. Anything left in brackets, such as `[patient]` or `[phone]`, is a blank: write in what belongs there, or take it out.
4. **Aftercare** stands apart: it is general advice, not from the visit's notes. Read it and tick **I have read the aftercare**, or press **Take Out**. Until then the summary cannot be
   printed, sent or filed. When none came with the draft, the line over it says so and the list says why; **Write Again** asks for it once more.

   ![The Visit Summary window with aftercare, and a medicine in it with its dose and times to confirm or take out](../screenshots/howto-visit-summary.png)

5. Every medicine in the aftercare, its dose, and how often and how long to take it is listed under **To Check**, also when it is in the notes. In the rest of the summary, what does not stand
   so in the notes is. Take it out, or select it and press **Confirm**, one by one.
6. **Print**, **E-mail** (opens the e-mail window with the text and the patient's address; you send it) or **Save to Images**.

## Keep your own aftercare

When the aftercare says what your practice wants to say, press **Use This Next Time** and tick the procedures it is for. From then on it is used word for word at every visit that had them,
instead of a drafted one, still to be read and ticked. A text that names a medicine, a dose or how long to take one cannot be kept: that is for one patient, not for all. **Stop Using This** goes back to drafts. It needs the **Setup** permission.

Reference: [the design](../specs/scribe-orders-documents-visits.md), section 2.
