# Find a patient by a claim number

A payer's letter, website or call names a claim by the payer's own claim number, or by the claim number Open PMS sent. Type either
number in **Select Patient** to find the patient.

![Select Patient with a claim number typed in Claim Number, under Invoice Number, and the one patient it found](../screenshots/howto-find-patient-by-claim-number.png)

## Find the patient

1. Open **Select Patient** (the **Select Patient** button on the main toolbar).
2. Type the number in **Claim Number** and click **Search**. Spaces around it and the letter case do not matter; the whole number is
   needed, not part of it.
3. Choose the patient. The claim is in the patient's **Account**; **Edit Claim** shows the payer's number as **Original Reference Num**
   and the number Open PMS sent as **Claim Identifier**.

**Claim Number** combines with the other boxes like they combine with each other, for example with **Last Name**.

## Where the payer's number comes from

Open PMS saves the payer's claim number on the claim from a claim acknowledgement or status (277) or an ERA that names it, when the claim
does not have one yet; staff can also type it in Edit Claim. See [the payer's claim number on the claim](../specs/payer-claim-number.md)
and [the design of the search](../specs/find-patient-by-claim-number.md).
