# Sort the Select Patient list

Click a column header in **Select Patient** to list the patients in that column's order: by patient number, name, age, status or phone
number.

![Select Patient sorted by Age, youngest first, with the arrow on the Age header (fictional patients)](../screenshots/howto-patient-select-sort.png)

## Sort the list

1. Open **Select Patient** and search as usual.
2. Click the header of **PatNum**, **LastName**, **First Name**, **Age**, **Status**, **Hm Phone**, **Wk Phone** or **Wireless Ph**. The list
   is sorted by it, lowest or A first, and an arrow pointing up shows on the header.
3. Click the same header again to reverse the order (the arrow points down). Click another of these headers to sort by it instead.

The sort covers every patient the search matches, not just the 40 on the page: page 1 sorted by PatNum shows the lowest numbers of all of
them, and **Next 40** and **Previous 40** go on in that order. After **Get All**, the sorted list still shows all.

The order stays while the window is open, also for a new search. The next Select Patient window starts in the usual order, by name.

## How each column sorts

- **Age:** youngest first (by birth date, so babies of a few months are in order). Patients without a birth date come last.
- **Status:** by the status's name, A to Z (Archived, Deceased, Inactive, NonPatient, Patient, Prospective).
- **Phones:** by the number as it is stored. Patients without that number come last.
- Patients that tie (the same age or status) are listed by name.

Other columns do nothing when clicked. A column the practice hid in **Setup > Display Fields** can't be sorted by; a renamed one still can.

See [the design](../specs/patient-select-sort.md).
