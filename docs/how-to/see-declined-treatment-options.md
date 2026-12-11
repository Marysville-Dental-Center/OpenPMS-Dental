# See which treatment options a patient declined

When the provider saves several treatment plans as options and the patient signs one in the patient portal or on the chairside tablet,
Open PMS keeps the others as declined: nothing is deleted, and the Treatment Plan module shows what the patient chose.

![The Treatment Plan module's plan list: an Active plan, an option signed first and later declined, an option declined, both naming the option chosen](../screenshots/howto-declined-treatment-plans.png)

## Read the plan list

- A declined option shows a second line under its heading: **Declined** with the date, and the option the patient chose.
- An option the patient signed earlier and changed later shows **Signed** with its date, **later declined** with the date, and the option
  chosen instead. It keeps its signature.
- A declined option opens, prints and e-mails as before. **Sign** refuses it: the patient's choice was another option.

## Offer a declined option again

If the patient changes their mind, select the plan the option was saved from, and click **Save TP** to save the option again. The patient
sees the new saved plan in the portal or on the tablet and signs it; the plan they signed before is then shown as later declined.

See [the design](../specs/declined-treatment-plans.md).
