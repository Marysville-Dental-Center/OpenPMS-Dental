# API-SET-2: forms' due rules and minors in the form

Package API-SET-2 of [api-practice-settings.md](../specs/api-practice-settings.md) (section 7): Setup > eForms' **Due Rules** tab and the
Forms tab's **Due when** column (section 5), and minors in the form (section 4.1). This note says what is done and what is left.

## Part 0: the client

The specification pin moved to OpenPMS-Dental-API `e0a021f` (minors in the form); `tools/api-client/operations.txt` gained
`listFormsRules`, `createFormsRule`, `getFormsRule`, `updateFormsRule` and `deleteFormsRule`, and the generated client was regenerated
(8401c63d2).

## Due rules

**Logic** (`OpenPmsDentalBusiness/Api/Forms/FormsRuleLogic.cs`, testable without a window or a database):

- `FormsRuleDraft` is the edit window's rows; `FromRule`, `ToCreate` (only the chosen trigger's fields) and `ToUpdate` (only the fields
  changed, a cleared field sent as JSON `null`; nothing when nothing changed; a saved rule's form and trigger never change).
- `Check` says each problem in the window's words before anything is sent: no form, days out of 0 to 3650, ages out of 0 to 150 or reversed,
  no appointment type or plan checked, a plan both due and never asked, procedure code ranges (one a line, `From-To` or one code, `to`
  for codes with their own hyphen, the same length, not backwards, known codes, at most 100), an undated cut-off without a date, a task
  without a task list, at most 20 answers named.
- `GetMissingPermission`: saving needs **Patient Services Setup**, checked before the request so the click says what is missing.
- `GetSaveProblem`: a `409` or `422` as the API's message, each field by the window's label.
- The texts: `GetWhenText` ("Before visits of New Patient Exam, each visit", "Planned treatment D2740-D2799, once", "Every patient, every
  365 days"), `GetAgesText`, `GetClinicText`, and `GetDueWhenOfForm` for the Forms tab's column.
- The order: `GetItemOrderNew` puts a new rule last; `GetOrderChanges` makes Up and Down trade two neighbours' `ItemOrder`, or numbers
  every rule by its place when orders are missing or shared.

**Client** (`FormsRulesClient.cs`): served when the capabilities list the five operations; a part turned off or a server without them says
so in staff words and the other tabs work. The list is read page by page (100 a page, at most 1000 rules). The list carries no `ETag`, so
an edit, a delete and each rule Up and Down change first read the rule again (`getFormsRule`), and a rule whose `DateTStamp` differs from
the list's is refused as changed elsewhere; `PUT` and `DELETE` send the read's `ETag` in `If-Match`; `412` reads the list again and says
so; `createFormsRule` sends an idempotency key.

**Windows:**

- **Setup > eForms > Due Rules** (`FrmEFormDefs`, `FormsRulesView.cs`): the grid (form, due when, ages, clinic with clinics, before visit,
  staff only), Add, Edit (or a double-click), Delete (asked first), Up, Down, Reload; shown only with an API address, and when the API does
  not serve the rules the tab says why. Opening needs Setup, as the window always has.
- **Edit Due Rule** (`FrmFormsDueRuleEdit`): Form, Clinic (with clinics), How often (once, each visit, every so many days), Ages, Required
  before the visit, Only with staff present; **Due for** shows only the chosen trigger's rows (every patient; appointment types or every
  visit; procedure code ranges; discount plans or any, plans never asked, joined on or after, the undated cut-off); **When signed** files
  a task (task list, priority, text, the answers named, from the form's fields' reportable names). A saved rule's form and trigger are shown,
  not offered. A `409` or `422` keeps the window open with what was typed; a `412` closes it and reads the list again. Hidden records are
  offered only when the rule names them; a record this computer does not have is kept by its number.
- **Due when** column in the Forms tab, only while the API serves the rules.

**Tests** (OpenPmsApiTests): `FormsRulesTests` (list page by page, not served and turned off, each trigger's JSON both ways, update with
`If-Match` and cleared fields, `412`, `422` by the window's labels, `409`, `403`, delete, Up and Down, the order rules, the checks, the code
ranges, the texts, the permission, the field labels, the forms' reportable names) against the fake API's `FakeFormsRulesApi`;
`EFormsWindowGallery` (the tab and the column only when served, the edit window's rows per trigger and their round trip, the layout audit
of every new state, the gallery and the how-to pictures).

**Decided here** (not in the design; for the owner's review):

- The undated cut-off is typed as a number with a hint; a button for the newest membership number would read the database, which a new
  feature does not.
- The Due when column shows only while the API serves the rules, not merely with an API address.
- A new rule's form is the one selected in the Forms tab.
- The note under the grid says only that Up and Down set the order; what the order means is the API's.

**How-to:** [set up patient forms and the Patient App](../how-to/set-up-patient-forms-and-the-patient-app.md), "Make a form due".
[ui-organization.md](../specs/ui-organization.md) #43; `entry-points.tsv` `forms-due-rules`.

## The pictures of the due rules

Gallery G-API-SET-2 (its due-rules group), approved by the owner on 2026-12-08 (`approved.tsv`, after at 78b0889b5): `OPMS_APISET1_GALLERY` draws `eforms-duerules`, `eforms-duerules-notserved`, `eforms-forms` (the Due
when column), and `duerule-new`, `duerule-appointment`, `duerule-treatment`, `duerule-discountplan`, `duerule-interval-noclinics`, at 100% and
150%. The how-to's three screenshots are in.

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

**The pictures:** gallery G-API-SET-2 (its minors group, approved by the owner on 2026-12-08; `approved.tsv`, after at 2276300a3; `OPMS_APISET2_GALLERY`: the text field editor plain, used as the signer's name and relationship with
"Patient is a minor", the signature box editor with it, the picker, the picker with it selected, Fill eForm for a minor and for an adult; 100%
and 150%), before at 8401c63d2 and after; the how-to's screenshot (`howto-eforms-minor-field.png`). The audit found one fault, Open Dental's:
the text field editor's "... has the following value(s)" label overlapped its box by 1 px; it is 2 px narrower. The signature pad is not drawn
off screen, before or after.

**The Full run** on 78b0889b5 failed one test, BINBTests' S3a-14g check that each `FillFieldsFromControls()` in Fill eForm is first in
a try of its own whose first catch is `Helper32Exception`: the minor age read called it inside a larger try. 24a6c7729 gives it its own; the
check counts five such calls.
