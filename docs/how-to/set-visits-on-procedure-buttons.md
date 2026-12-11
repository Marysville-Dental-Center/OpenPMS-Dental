# Set visits on procedure buttons

Give a procedure button's codes their visits, so a treatment plan made with several buttons comes out in visit order: an implant at visits
1 to 4, then a crown at 5 and 6.

## Set the visits

1. **Setup** > **Chart** > **Procedure Buttons**, then double-click a button (or **Add**).
2. In **Add Procedure Codes** each code shows its **Abbreviation** and a **Visit**. Type a visit (1 to 99) in the Visit cell, or select
   several codes and pick **Visit of selected**. Leave it blank for a code that takes the Chart's Priority box instead.
3. Click **Save**.

![Edit Procedure Button for an implant: the extraction and graft at visit 1, the implant at 2, the abutment at 3, the crown at 4](../screenshots/howto-button-visits.png)

## Plan with them

In the **Chart** module, with the entry status **TreatPlan**, click the button. Each code is planned at the patient's last planned visit
plus its own visit, as a Tx Plan priority: the first button gives visits 1 to 4, and a crown button (visits 1 and 2) clicked next gives 5
and 6, never visit 1 again. The **Treatment Plan** module groups and subtotals the procedures by visit.

![The Treatment Plan module: the implant's procedures at visits 1 to 4, the crown's at 5 and 6](../screenshots/howto-tp-visits.png)

Visits are the Tx Plan priorities in their list order (**Setup** > **Definitions** > **Treat' Plan Priorities**). When the list is
shorter than the visits a plan needs, the program adds the missing numbers at its end. Other entry statuses ignore the visits.

See [the design](../specs/fb3-revisions.md#6-fb-3e-visits-on-procedure-buttons).
