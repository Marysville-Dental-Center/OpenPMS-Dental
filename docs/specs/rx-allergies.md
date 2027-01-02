# A prescription and the patient's allergies (RX-ALLERGIES)

Before this, a prescription was compared with the patient's allergies in one place only: a drug picked from the practice's list whose entry has a rule for that allergy. A drug that was typed, one of the list without a rule, a name changed afterwards and an old
prescription printed again went out without a word.

## 1. The allergies are shown

- **Edit Rx** shows the patient's active allergies at the top, beside the date and above the drug, and **New Rx** beside the list: each in a line, whole, with its reaction. A long list scrolls; nothing is cut.
- Without an allergy, **No known allergies** and **Not recorded** are two different things. The first needs an entry that says so: the one that Preferences names for it (`AllergiesIndicateNone`), or one that is called so by name (No Known Allergies, NKA, NKDA).
- Nowhere does the program say that there is no conflict. It compares names and a few families of drugs, and knows no more.

The allergies are read in the background as the window opens, by the same reads as the Chart's (`listAllergies`, `listAllergyDefs`); there is no new operation.

## 2. The question

"Codeine 30 mg: this patient is allergic to Codeine (Hives). Prescribe it anyway?" It begins at No. Several allergies stand in one question, joined by "and", in the order of the chart.

- **When:** at Save of a new prescription, and of a stored one whose drug is another or whose status becomes another than Unsent, but not when only its directions change. At Print, Pat Instr. and View in Edit Rx always, as the allergy may have been entered since; View is among them because
  the printed prescription can be printed again from there. At Print in Rx Manage for each prescription that is marked.
- **No** saves and prints nothing, and the window stays. In Rx Manage a No prints none of those that are marked.
- **Once** for each drug and allergy in a window. Another name of the drug is another question.
- **The rules of the practice's list** come as before. What a rule has just said isn't asked a second time. An allergy called Other is asked about all the same, because a rule names only that word.
- **When the allergies can't be read,** the window says so, and the prescription is neither saved nor printed.

**When the server asks.** With the feature `AllergyAsked` on `/rxpats` the OpenPMS API makes the same comparison, so that a prescription is asked about whichever program writes it. The windows then ask nothing by themselves and show the API's question:

- A save sends `Answers`, even empty, in `AllergiesSeen` the allergies that a rule of the list has just named, and in `RxAlertsSeen` all alerts of the list that New Rx has just shown, so that nobody is asked twice. The API answers `409` `question` `rx_allergy`. Yes is sent with the same save again; No saves nothing.
- Before Print, Pat Instr. and View, and before Print in Rx Manage, `printRxPats` with `CheckOnly` asks about all of them in one question. After the printer the same operation says that they are printed.
- The API may ask where the program's own comparison finds nothing: a rule of the practice's list for an allergy counts there however the drug was typed. Its question is shown in its own words.
- The API keeps a Yes for the prescription and the allergy until the drug is another: a print after it asks nothing more, on any computer.
- When the allergies can't be read for the box, it says so, and the API asks all the same. When the API doesn't answer, nothing is saved or printed.

An earlier server, 1.0.0 among them, gets none of these members and the windows ask as above.

## 3. When two names have something in common

The rule is the same as the web app's. Both have the same lists of words, `OpenPmsDentalBusiness/Resources/rx-allergy-words.json`, and read the same cases, `tests/Shared/rx-allergy-cases.json`. In this order:

- Capitals and accents don't count, and whatever isn't a letter parts two words, so numbers don't count either.
- Words of two letters, and words that stand in many names (drug, allergy, tablet, sodium, acid, with), say nothing. Two names of such words alone are compared whole.
- An s at the end of a word of five letters or more doesn't count.
- A short list has other words for the same substance, and the brands that say it: PCN for penicillin, APAP and Tylenol for acetaminophen, Keflex for cephalexin. A brand of two substances, as Percocet, counts as both. No other likeness is looked for, and a typing error isn't
  found.
- One word in common is then enough, whichever name it stands in.
- For an allergy called Other its reaction text counts like a name. For any other allergy the reaction doesn't count.
- The medication that the practice's list links to the allergy counts too, with its generic one, by name and by RxNorm number. A brand of the practice's medications that is typed whole stands for its generic one.

**Families of drugs** (amoxicillin for an allergy to penicillin) are data: the groups under `families` in the lists, each with its members and the mark `approved`. One without the mark is as if it weren't there. The owner approved all seven on January 1, 2027
([decision](../decisions/owner-questions.md#a-prescription-and-related-drugs-2027-01-01)): penicillins, cephalosporins, both together, macrolides, sulfa antibiotics, aspirin and similar, codeine-type opioids.

- "Amoxicillin 500 mg: this patient is allergic to Penicillin (Rash), and amoxicillin is a penicillin. Prescribe it anyway?" When the drug has the family's own name, the sentence is about the allergy. A mixed group has words of its own (`say`).
- An allergy that the drug meets by name is asked about by its name alone. Those by name come first, and each related one has a sentence of its own.
- Of two groups that hold the same pair the smaller one counts.

A new group begins without the mark. Its cases are then marked `isUndecided`, with what would be asked beside them (`wordsWhenApproved`), and the tests hold the program to both. The lists have a `version`, which the server tells with its question (`wordsVersion`).

**A gap:** "Z-Pak" written alone isn't found, since its two parts are short or stand in other names too. "Zithromax Z-Pak" is. It is written as a case and waits for the next version of the lists, in all three programs at once.

## 4. In the program

`RxAllergies` has the patient's active allergies and finds those that a drug meets; `RxAllergyWords` compares; `RxAllergyQuestions` knows what has been asked. `RxAllergiesL` fills the box and asks, for `FormRxEdit`, `FormRxSelect` and `FormRxManage`.
With a server that asks, `RxAllergiesL.GetAsk` gives the saves of `PrescriptionSaves` what they need to show its question.
Tests: `BPROCTests` (`RxAllergyTests` in the windows, `RxAllergyCasesTests` for the rule) and `OpenPmsApiTests` (`ClinicalRxTests`, `MedicalWindowTests`: a server that asks, and 1.0.0). Against a real server of the trial: `ApiTrialTests` (`RxAllergiesRealServerTests`, [README](../../tests/ApiTrialTests/README.md#one-window-alone-against-the-service)). Gallery **G-RX-ALLERGIES** (`BPROCTests/RxAllergyGallery`, `OPMS_RX_ALLERGIES_GALLERY`): New Rx and Edit Rx, before and after, at 100% and 150%. Not yet approved by the owner.
