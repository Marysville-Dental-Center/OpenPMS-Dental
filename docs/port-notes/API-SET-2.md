# API-SET-2: forms' due rules and minors in the form

## Minors in the form

Design: [api-practice-settings.md](../specs/api-practice-settings.md) section 4.1 (the owner, 2026-12-07, "Link to the form"); the
specification's forms part (OpenPMS-Dental-API e0a021f, pinned by part 0). The API service resolves the same names on its side.

**The rules** (`OpenPmsDentalBusiness/EForms/EFormMinorRules.cs`, no window, no database): the reserved names `{PatientIsMinor}`,
`SignerName` and `SignerRelationship`; the designer's text "Patient is a minor"; the label refusal (the reserved name in any case, with
spaces); the parent box's text to the stored `ConditionalParent` and back; "Used as" from and to the Reportable Name (compared without regard
to case); the condition on a filled form (`EFormField.PatientMinor`, not a column: NotResolved, Minor, NotMinor); and the minor age from the
forms part of the settings catalog.

- **Hidden for an adult:** `EFormFields.SetIsHiddenConditFlags` hides a field with the condition, and its conditional children, when its
  `PatientMinor` is NotMinor, so it is not shown, not required (`EForms.ValidateRequired`), not imported and prints like any hidden
  conditional field. NotResolved shows it, as Open Dental shows a child whose parent can't be read; that is the state of a form read outside
  the fill window, whose answers for an adult were saved empty.
- **Never a label:** `EFormFieldChildren.GetParentKey` is empty for the reserved name and `SetIsHiddenConditFlags` skips a parent labelled
  with it, so a field carrying it (from an import) has no children, and a rename never moves the condition's fields.

**The designer:** every field editor that offers a conditional parent (text, label, date, check box, radio buttons, signature box,
medication list, patient list, Ins Pick) keeps Open Dental's boxes through `WpfControls.EFormConditionBoxes`. The parent picker
(`FrmEFormFieldPicker`) lists **Patient is a minor** first and returns `{PatientIsMinor}` with no value, also for Set Condition and the page
condition (its instruction, now across the window, adds that Patient is a minor shows the field only for a patient younger than the minor age); the editor shows it as "Patient is a minor" with the value box and its Pick unavailable, and saves an empty `ConditionalValue`.
"Patient is a minor" typed by hand is the condition unless a field of the form has that label (Open Dental's meaning kept). The parent check
of the text and radio button editors accepts the condition. Every editor refuses `{PatientIsMinor}` as its label (for the label field its
text, for the medication list its title), saying it is the built-in condition's name. The designer marks the condition's fields "(cnd)" as
other conditional children.

**Used as** (text field editor, under Reportable Name; the window is 25 px taller): None, Signer's name, Signer's relationship. Choosing one
writes `SignerName` or `SignerRelationship` into the Reportable Name; choosing None clears a signer's name there and keeps any other name.
Typing either name in the Reportable Name (any case) selects its choice, and any other name selects None. Save stores the name as the
specification spells it.

**The fill window** (`FrmEFormFillEdit`): on Load, for a form with the condition, the patient's birth date is compared with the minor age on
the form's date (today for a new form). The patient's age decides alone below 1 and from 21 (the setting's limits); in between, with an
OpenPMS API address, the forms settings are read as API-SET-1 reads the catalog (`ApiSettingsClient.Read`, part Forms, entry
`Forms.MinorAge`, else its default) on a background thread, 18 meanwhile, and the fields are shown again if the answer changes. Without an
address, or when the API does not answer (logged under `EFormMinor`), the minor age is 18, the specification's default. A birth date that is
not known is not a minor (the API's rule: only a patient known to be younger sees the fields). Change Pat works it out again. On Save, the
answers of the fields the condition hides are emptied before the form is stored. The program's fill and sign path never asks for the signer's
name or relationship, so nothing is asked again; the "Used as" answers are stored like any other.

**Tests:** EFormTests `EFormMinorTests` (14: the reserved name never a label, label refusal, parent text, the parent check, resolution for a
minor, an adult, no birth date, a birthday on the day and 29 February, when the age is needed, hidden flags with children, required, stored
empty, the cascade to a grandchild matched on its parent's label cut to 255 characters (hidden, not required, stored empty, row kept), Used as round trip and case, the minor age from the catalog and the default); OpenPmsApiTests `EFormMinorsGallery` (the layout audit
of every state, the text field editor's Used as and condition saved as the reserved names, the signature box editor, the picker);
EFormPrintTests `MinorOnlyFields_HiddenForAnAdult_PrintLikeHiddenConditionalFields` (with a child and a grandchild). The cascade is the API
service's (OpenPMS-Dental-API-Service 2d7ad8a).

**The pictures:** gallery G-API-SET-2-B (`OPMS_APISET2_GALLERY`: the text field editor plain, used as the signer's name and relationship with
"Patient is a minor", the signature box editor with it, the picker, the picker with it selected, Fill eForm for a minor and for an adult; 100%
and 150%), before at 8401c63d2 and after; the how-to's screenshot (`howto-eforms-minor-field.png`). The audit found one fault, Open Dental's:
the text field editor's "... has the following value(s)" label overlapped its box by 1 px; it is 2 px narrower. The signature pad is not drawn
off screen, before or after.
