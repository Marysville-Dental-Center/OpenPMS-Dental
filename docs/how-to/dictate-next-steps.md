# Dictate next steps, a lab case or medical history

Say what should happen next, and Open PMS opens the right window with your words filled in: the planned appointment, the task, the referral, the lab case. You check that
window and save it as always. Nothing is saved by the dictation itself.

It needs dictation and drafts turned on for the practice ([Set up dictation](set-up-dictation.md#6-turn-on-drafts)) and the **Dictate** permission.

## Next steps, from the Chart

1. Select the patient, open the **Chart**, tab **Dictation**, press **Dictate** and choose **Next Steps**, **Lab Case** or **Medical History**.
2. Say it, for example: "Crown prep on fourteen in two weeks. Have the front desk call about the insurance before that. Refer to Doctor Placeholder for the implant."
3. Press **Stop and Send**. Each step becomes a line.

   ![The list with an appointment, a task, a referral, a prescription that cannot be opened, and a lab case](../screenshots/howto-dictate-next-steps.png)

4. Select a line and press **Open**. Check the window, complete it, and press its **Save**. The line is then done and leaves the list. If you close the window without saving, the
   line stays.

| Line | Opens | Filled in | You add |
|---|---|---|---|
| **Appointment** | A new planned appointment | The note with when, the provider, the planned procedures it names | Length, and the time when it is scheduled |
| **Task** | A new task on this patient, after you choose its list | The text | Who it is for |
| **Referral** | Referrals for Patient, with a new Referred To | The note, and the doctor when you said "Doctor" or the first name with the last, and the list has that name once | The doctor, when it was not found |
| **Lab case** | Edit Lab Case | Instructions, the due date, the lab when you have only one | The lab |
| **Allergy**, **Medication**, **Problem** | Medical, on that tab | Nothing: the words are shown beside the list | The entry itself |
| **Prescription** | Nothing | | Write it with **New Rx** |
| **Not read** | Nothing: you said it, and no step has it | | Enter it where it belongs, or take the line away |

- **Allergies, medications and problems are never entered for you.** Read the words beside the list and enter what is right.
- **Prescriptions are not dictated.** One you said is listed, so that it is not forgotten.
- **Permissions** are those of each window.

## In Edit Lab Case and Medical

Both windows have their own **Dictate** button.

- **Edit Lab Case:** say the restoration, teeth, material, shade, when it is due, and anything the lab should know. The instructions and the due date are filled in. "In ten days"
  becomes a date, counted from the day you said it; "before her next visit" does not, and is written in the instructions for you to enter a date. When the window has another due date already, yours is
  written in the instructions, and the window says so.

  ![Edit Lab Case filled from a dictation, with what to check in red](../screenshots/howto-dictate-lab-case.png)

- **Medical:** say the allergies, medications and problems. The words are shown beside each list, and its tab says how many: **Problems (1)**. Open each of them before **Save**, which closes the
  dictation; it asks when you have not.

  ![Medical, Medications, with the dictated words beside the list](../screenshots/howto-dictate-medical.png)

With drafts off, your words go into the lab case's instructions, or beside Medical's lists, as you said them.

Reference: [the design](../specs/scribe-orders-documents-visits.md#1-orders-next-steps-lab-slips-medical-history-scribe-6) and [the port note](../port-notes/SCRIBE-6.md).
