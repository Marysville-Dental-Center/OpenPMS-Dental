# Give each patient their own e-mail address

Each patient has a different e-mail address, or none: no two patients share one (a family's members too). Charts whose status is
**Non-patient**, **Archived** or **Deleted** are exempt: they may share an address with anyone. The program stops a save that would give a patient an address another patient has, and names that patient. Before the update that brings
this rule, the patients who share an address are corrected.

![Patients Sharing an E-mail Address: each address on more than one patient's chart, with the patients who have it](../screenshots/howto-unique-email-shared.png)

## Before the update

1. When the update starts, it first checks the addresses. If any patients share one, it shows **Patients Sharing an E-mail Address**
   (above) and changes nothing. Click **Print** or **Export** to keep the list, then **Close**.
2. In the version you ran before, open each listed patient (**Family** module, **Edit Patient**) and give each one their own address, or
   clear it (for example, a child who has none of their own). A duplicate chart of the same person can instead be merged (**Merge
   Patients**): the chart merged from is archived and its address moves to the chart kept.
3. Start the update again. It runs once no two patients share an address.

## Every day

- **Edit Patient:** saving an address another patient already has shows "This e-mail address is already on another patient's chart:" with
  that patient's name and PatNum. Use a different address, or none.

  ![Edit Patient: the e-mail and phone box, with Phones same for entire family](../screenshots/howto-unique-email-patient-edit.png)

- **Phones same for entire family** copies the phones and the text permission to the family; each member keeps their own address.
- **Add Family:** each member's address is typed for that member; two members with the same address are refused.
- **HL7 messages** from another program: a message with another patient's address is taken without it; the patient keeps the address they had, and
  the message's note says so.
- **Merging patients:** the patient merged from loses its address; the patient merged into gets it when it has none.

## Check at any time

**Reports** > **Standard** > **Lists** > **Patients Sharing an E-mail Address** opens the same list. After the update it is always empty.

Reference: [the design](../specs/unique-patient-email.md), [port note UNIQUE-EMAIL](../port-notes/UNIQUE-EMAIL.md).
