# See which treatment options a patient declined

When the provider saves several treatment plans as options and the patient signs one in the patient portal or on the chairside tablet,
Open PMS keeps the others as declined: nothing is deleted, and the Treatment Plan module shows what the patient chose.

![The Treatment Plan module's plan list: an Active plan, an option signed first and later declined, an option declined, with the Declined column](../screenshots/howto-declined-treatment-plans.png)

## Read the plan list

- A declined option shows the date in the **Declined** column and the option the patient chose in the **Chose** column.
- An option the patient signed earlier and changed later has both: an X in **Signed** (it keeps its signature) and the date in **Declined**.
- When a plan names a responsible party, the name is in the **Resp Party** column.
- These columns show only for a patient who has such plans. When a plan names a responsible party too, scroll the list sideways to see it.
- A declined option opens, prints and e-mails as before. **Sign** refuses it: the patient's choice was another option.

## Offer a declined option again

If the patient changes their mind, select the plan the option was saved from, and click **Save TP** to save the option again. The patient
sees the new saved plan in the portal or on the tablet and signs it; the plan they signed before then shows a Declined date too.

See [the design](../specs/declined-treatment-plans.md).
