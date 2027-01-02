# Text that fits on every sheet (SHEET-FIT)

Status: built, in 1.1. It follows the work of 1.0.5 on prescriptions (`SheetTextFit`, `SheetPrescriptionRoom`, `OwnPrescriptionLayout`).

## Why

A text that has no room in its field is asked about before a sheet is printed. Only on prescriptions does the program first try smaller letters. On a label, a slip or a letter it asks at once, and after
a Yes the paper lacks what had no room: a mailing label its line with the city, a lab slip the patient's last name, a letter the doctor's.

## The rule

1. **A field that may grow grows, as today.** Every other text without room gets smaller by half points: names and addresses down to 6 points, every other text down to 8. If that is not enough it goes back to its own size.
   A text whose feet have room keeps its size, though the tails of g and y are cut. Once it has to be smaller anyway, half of its tails are to be seen too, if a size allows that.
2. **Labels, the deposit slip and the check have one page.** When a text ends below it, all names and addresses get half a point smaller together and the sheet is laid out anew from the beginning, down to 6 points. Amounts and
   dates keep their size. Prescriptions have a rule of their own, below.
3. **Then the user is asked.** The question names each field in staff's words ("the patient's name"), not by its name in the setup.
4. **After a Yes a person's name is shortened, never cut,** where the program knows its parts: first without the preferred name, then without titles and middle names, then with the first name's initial ("J. Sample"). Never less.
   Jr, Sr, II, III and IV stay with the last name. If that has no room either, a label and a lab slip are refused; on any other sheet the name is cut, and the question has said so. On a lab slip the first name is never an initial: the
   work could be made for the patient's brother. A label or a lab slip without room for the patient's name is also refused when there was no answer to who it is.
5. **A label without its whole city line is refused,** whatever was agreed to, and says what to do: shorten the address, or use a larger label. This also holds for the labels of a list, whose name, street and city are one text, and for a fixed text of a
   practice's own label that has the city in it. Any other text of such a label, as a note, is asked about.
6. **A paper that the patient signs** (a sheet with a box for a signature) never has a part of the last name only: when a field of `LastNames` in `sheet-names.json` has no room at 6 points, it is refused, as a label is. The form is saved in the chart by then and keeps its own fields, so the
   message says so, and that it has to be filled out again once the field is larger.

What is a name or an address is a list of field names (`sheet-names.json`, one file for this program and the web app), compared whole. A rule such as "contains *name*" would also catch `ins1GroupName`.

## Where the parts of a name come from

With the OpenPMS API the server fills the sheet, and what comes back is finished text. So neither the filling nor the text says which word is the last name ("van der Berg", "Sample Jr").

- Only when a name has no room even at 6 points, the program looks up who it is: the patient of the sheet, the guarantor, its referral, or a provider, by what the field is for. The name is shortened only when the whole text of the
  field, or all that stands for a word in brackets, is that person's name as the program writes it: a part of a text can be a part of somebody else's name. So it does not matter who filled the sheet, and a saved sheet that is
  opened again works too. Patient and referral are read before the print's own work, under the usual progress window, and once for all sheets of a print. When there is no answer, nobody is asked for again in that print, and nothing
  is shortened. A PDF or a print that the program makes with nobody there reads nobody, and shortens only the names of providers, who are in memory.
- A fixed text such as "Patient: [nameFL]" is known from the sheet's layout: its text has the word in brackets, and the filled one fits around it. A stored sheet does not say which built-in layout it was made from: the one of its kind is taken, or each of them for
  a patient's label and for forms. Without a layout that fits, it counts as any other text and stops at 8 points.
- A referral that is not a person, and a carrier, have no first name, and are not shortened.

## Built-in sheets that the API fills

The API has its own copy of the built-in layouts, which can be older. From 1.1 what 1.0.5 does for the three prescriptions holds for every built-in sheet that `fillSheet` fills: the places and sizes are this version's, the texts
are the API's. When the two layouts do not have the same fields, the whole sheet stays as the API sent it, with a line in the log. A built-in layout changes in the program and in the API in the same release.

Each field is paired by its number in the layout (`SheetFieldDefNum`), which the API's copy has too; its kind and name have to be the same. Rx, Rx Multi and Lab Slip have fields without a number of their own: these are paired by name, and fixed
texts by their words. A fixed text with words in brackets is the one whose other words are the same.

## No empty paper

A text field has no frame of its own, so its empty end shows nothing. When only such ends would be on a sheet's last page, the field ends with the page before (`SheetUtil.TrimEmptyEnd`), on paper and in a PDF. Anything else there keeps the page: a
word, a line, a frame, a check box, a picture. The screen and the saved sheet keep the field's height.

On the built-in referral slip the patient's and the referral's name grow into a second line, as the addresses do, before they get smaller, and the heading "Patient" moves down with the patient's name: it was too narrow to be pushed by
the specialist's fields, and stood beside their city line. These are the only changes of a layout, for the API's copy in the same release: `GrowthBehavior` from `None` to `DownLocal` for `patient.nameFL` and `referral.nameFL`, and the
heading's width from 100 to 300, as the other headings have.

## The end of a letter

On a patient letter and a letter to a referral, the closing, the name below it and the last line of the text stand on one page, above the bottom margin (60 hundredths of an inch), on the first page as on any other. The dentist's name could
stand alone on the last paper, or so near to the paper's edge that many printers leave it out, and the same letter could have two papers and one page in its PDF. The rule (`SheetLetterEnd`):

1. The text is the lowest text field that grows (`DownGlobal`) and is not empty. Its closing is what stands below it, field after field, as long as each begins no more than 150 hundredths of an inch below the end of the one before. What is
   further down is the letter's foot. An empty text does not count, and a text only as far as its words go.
2. The height is the one on paper, which is 4% more than measured, for the PDF too: so both have the same pages.
3. When the text has pushed the closing down, and the closing would end below the bottom margin of the page that the text ends on, the text's last line that is not empty goes to the top of the next page, and the closing with it. The text
   above it stays.
4. The closing keeps the distance to the text's end that it has without a page break. On paper this distance was lost when the text went over two pages.
5. Empty lines at the text's end that would stand behind a page's end are left out.
6. A closing that is higher than a page is broken as any other sheet. A foot, or a closing that the layout itself has in the margin, makes no second page.

Every other sheet has its pages as before: one page as long as all of it ends above the paper's edge.

## PDF and paper

A field has 4% more height on paper than in a PDF, so four lines of a practice's address fit on a printed prescription and are asked about in its PDF. A PDF takes the same height from now on.

## Several prescriptions on one sheet, per prescription

1.0.5 refuses every Rx Multi that needs a second paper. A practice's own layout that is made for two pages is printed again when each prescription has its patient, drug, directions and signature on one paper, and no paper has a
line for a signature without its drug. A prescription's part of the sheet begins with the topmost of its numbered fields and ends where the next one in the same column begins; each line or box for a signature belongs to the part that it
stands in. Each prescription has to have one below its drug, and only an unused place, with its large VOID, needs none: one line for all of them, or a fixed text to sign on, would leave a paper with a drug that nobody signed. In
doubt the sheet is refused: a good layout that is refused can be changed, a loose signature cannot be called back.

## What does not change

- A practice's own layout keeps its fields. Only the letters of a text without room get smaller.
- A sheet on which everything fits looks exactly as before.
- What is stored: the sizes and shortened names exist only on paper and in the PDF, never in the saved sheet.

## Tests

- The cases of the web app's builder (`tests/Shared/sheet-fit-*.json`), the same files for both programs: words, sizes, shorter names, what is asked about, what is refused.
- Letters with 1 to 160 lines, on paper and in a PDF (`SheetLetterEndTests`).
- Each label, the lab slip, the referral slip and the two letters with names and addresses of ordinary and of great length; the same sheets with short texts, compared with today's pictures.
- Against a real server: prescriptions, labels, a slip and a letter (`ApiTrialTests`).
