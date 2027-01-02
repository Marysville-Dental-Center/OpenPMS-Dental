# Write a prescription for a patient with allergies

Goal: see the patient's allergies while you prescribe, and know what Open PMS asks about.

1. In the Chart, click **New Rx**. The patient's active allergies stand at the right, each with its reaction.
2. Choose a drug from the list, or click **Blank** and type one. Edit Rx shows the allergies again, above the drug.
3. Click **Save** or **Print**. When the drug and an allergy have a name in common, Open PMS asks: "Codeine 30 mg: this patient is allergic to Codeine (Hives). Prescribe it anyway?" **No** saves and prints nothing.

![Edit Rx of a fictional patient: the allergies to codeine, penicillin and others with their reactions, at the right above the drug](../screenshots/howto-rx-allergies.png)

Printing an old prescription, in its window or in **Rx Manage**, asks the same.

It also asks about related drugs: "Amoxicillin 500 mg: this patient is allergic to Penicillin (Rash), and amoxicillin is a penicillin. Prescribe it anyway?" It knows penicillins, cephalosporins, these two together, macrolides, sulfa antibiotics, aspirin and similar painkillers, and opioids of
the codeine kind, with their common brands.

**Without a question, a drug isn't known to be safe.** Open PMS compares names and the families above, and no others. It doesn't find a name with a typing error. Read the list.

- **Z-Pak** written alone isn't found. Write "Zithromax Z-Pak" or "Azithromycin".
- **No known allergies** means that somebody entered that. **Not recorded** means that nobody has entered anything: ask the patient.
- Allergies are entered in the patient's **Medical** window, tab Allergies.
- For more than the name, give a drug of the practice's list a rule of its own: **Lists > Prescriptions**, the drug, **Add Allergy**.

How the names are compared: [A prescription and the patient's allergies](../specs/rx-allergies.md).
