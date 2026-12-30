# Send statements and age accounts

Statements and aging are done by the practice's OpenPMS API: it makes the statements, draws them from the practice's statement layouts,
e-mails them, sends the electronic ones, and keeps every account's aging. Staff keep the windows they know: **Billing Options**, the
**Billing List**, the statement window and the Account module. Mail and in-person statements come back as a print batch to print.

![The Billing List with its Print Batches button above Defaults and the E-mail From box fixed](../screenshots/howto-billing-print-batches.png)

## Before you start

- Each computer has the API's address ([set up the OpenPMS API](set-up-the-openpms-api.md)). Without it, or while the API does not
  answer, statements and aging cannot be used: the windows say why and save nothing.
- The API's **Statements** and **Aging** jobs are on in Workflow Setup if the practice wants them to run on their own
  ([the workflow window](use-the-workflow-window.md)).

## Make and send statements

1. **Reports** > **Billing** (or the Account module's **Billing** button). In **Billing Options**, choose as before, then **Create List**.
   A progress window shows the API making the statements; **Cancel** stops it, and what it made stays: look in the
   Billing List. If the API stops answering for a while, the run goes on without the window.
2. In the **Billing List**, select the statements and click **Send**. The API e-mails the e-mail statements from the clinic's or the
   practice's statement address, and sends the electronic ones to the practice's vendor.
3. When it is done, the results list what was printed, e-mailed and sent; **Would you like to see skipped patnums?** lists each statement
   not sent with the reason (no e-mail address, the vendor refused it). Files for Output to File, ClaimX or EDS are saved to their folder,
   or a Save window asks where.
4. The mail and in-person statements open as one PDF. **Print** it, then answer **Did every statement print?** with **Yes**: they are
   marked sent. With **No**, the batch waits. Until then they are unsent: when you close the Billing List and it asks whether to delete
   all unsent bills, it says how many of them still wait to be printed, and **Yes** deletes those too.
5. A batch that waits: **Print Batches** in the Billing List, choose the batch (date, clinic, statements and pages), print it again.

## One statement

- In the Account module, **Statement**, **Receipt**, **Invoice** and **Limited** work as before; the PDF shown is the API's.
- In the statement window, **Preview** shows a fresh PDF, **Print** prints it, **E-mail** files it in the patient's documents and opens
  the e-mail window. A printed or e-mailed statement is marked sent.

## Aging

Aging runs after each payment, claim payment and completed appointment, and for everyone at the automated aging time. To age every account
now, the **A/R Manager**, **Finance Charges** and **Late Charges** windows run it with a progress window. The API keeps one aging at a time,
so Preferences no longer has **Clear aging lock**.

## Electronic statements

**Defaults** in the Billing List (or **Electronic Billing...** in Billing Defaults) opens **Electronic Billing**: type the vendor's user
name and password and **OK**. They go to the API's key store and are never shown again: the boxes stay empty with **(kept)** in them.
Leave them blank to keep the sign-in, type new ones to replace it, or click **Clear** and then Save to remove it.

![Electronic Billing with the sign-in kept by the API: the boxes empty with (kept)](../screenshots/howto-ebill-setup-kept.png)

## Merge Patients

**Tools** > **Misc Tools** > **Merge Patients** asks its questions as before, then the API does the merge, image files included.

Reference: [port note SP-STMT](../port-notes/SP-STMT.md); [the design](../specs/scheduled-processes-api.md#4-statements).
