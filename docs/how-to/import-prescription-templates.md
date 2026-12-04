# Import prescription templates from a file

Add many prescription templates at once from a CSV file (a spreadsheet saved as CSV), instead of typing each one in Rx Setup.

![The import preview: three templates to add, one already there](../screenshots/howto-rx-import-preview.png)

## Steps

1. Make the file: the first row names the columns, one template per row below it. Only **Drug** is required; the other columns are
   **Sig**, **Disp**, **Refills**, **Notes**, **IsControlled**, **IsProcRequired**, **PatientInstruction** and **RxCui**, in any order.
   For yes/no columns write `1`/`0`, `true`/`false` or `yes`/`no`. In a spreadsheet program, save it as **CSV UTF-8**.
2. Open **Setup > Prescriptions** and click **Import...**. Pick the file.
3. The preview lists every row. Rows the same as a template you already have say **Already there** and are skipped.
4. Click **Import**. The new templates appear in the list; edit them there as usual.

An example file of three templates:

```
Drug,Sig,Disp,Refills,Notes,IsControlled,IsProcRequired,PatientInstruction,RxCui
Amoxicillin 500 mg,Take 1 capsule three times a day until gone,21,0,For dental infection,0,0,Take with food. Finish every capsule.,308191
Ibuprofen 600 mg,Take 1 tablet every 6 hours as needed for pain,20,0,,0,0,Take with food or milk.,197806
Chlorhexidine 0.12% rinse,Rinse with 15 ml for 30 seconds twice a day,1 bottle (473 ml),1,,0,0,Do not swallow.,
```

**A file with a mistake is not imported at all.** The program lists each problem by row and column (the header is row 1, as in the
spreadsheet), for example *Row 12, Sig: 302 characters; at most 255*. Fix them and import again. Importing the same file twice adds nothing;
a row you changed is added as a new template, and **Combine** merges duplicates.

Import needs the **Setup** permission. Limits: 1 MB and 2,000 rows a file.

## More

The full design, with every column's limit: [rx-setup-import.md](../specs/rx-setup-import.md).
