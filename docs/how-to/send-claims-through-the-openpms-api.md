# Send claims and check eligibility through the OpenPMS API

Make the practice's OpenPMS API its clearinghouse: Open PMS sends claim batches to it, gets the payers' reports (999, 277, 835) from it and
asks it for eligibility. Staff keep the screens they know: **Send Claims**, **Get Reports**, eligibility from the insurance plan and ERAs in
Manage. There is no login or password to set: each computer uses its own connection to the API.

![Edit Clearinghouse with OpenPMS API chosen: the receiver fields filled, the line naming this computer's API connection](../screenshots/howto-clearinghouse-openpms-api.png)

## Before you start

- Each computer that sends claims or checks eligibility has the API's address ([set up the OpenPMS API](set-up-the-openpms-api.md)).
- The API offers the clearinghouse. If it does not, Send Claims says so and sends nothing.

## Set it up

The update to this version adds the **OpenPMS API** clearinghouse and makes it the default for dental claims and eligibility. To check
it, or to set up another one:

1. **Setup** > **Family / Insurance** > **Clearinghouses**, then double-click **OpenPMS API** (or **Add**).
2. In **Comm Bridge**, **OpenPMS API** is first. Choosing it hides what the connection does not use (the login, password, folders, ISA02,
   ISA04, the delimiters, Modem Port, Payors and the ERA list) and sets the receiver (`ZZ`, `OPENPMSAPI`), ISA15 `P` and the format
   `x837D_5010_dental`, which then stay read-only. With clinics, the connection is the practice's one row: a clinic's edit of it is
   read-only.
3. Fill the sender fields as for any clearinghouse, or leave the practice as the sender, and keep them the same once claims are sent:
   unsolicited 835s go to the sender of the latest batch.
4. Check the line under the X12 fields: it names this computer's API connection.
5. **Save**. In the Clearinghouses list, **Dental** and **Eligibility** under **Set Default** make a clearinghouse the default.

A claim to a payer the API reaches through the payer's website waits until a person sends it, and a claim sent by mail waits to be printed:
see [Claims to send](#claims-to-send).

### Who makes the claims: Legacy Open Dental claims

When the OpenPMS API serves the claims area, it makes, sends and receives the practice's claims itself; one setting, for the whole
database, decides whether it does:

1. **Setup** > **Family / Insurance** > **Clearinghouses**: the **Claims** group under the list (on a computer with the API's address).
2. **Legacy Open Dental claims** on: Open PMS makes and sends claims itself, through the clearinghouses in the list, as before. Off (the
   update writes it off): the OpenPMS API does, once it serves claims; until then nothing changes. A practice that sends claims through
   another clearinghouse, or CDAnet, turns it on. In the release that moves claims to the API for these practices too, on means only that Open PMS sends the claims and gets the reports; the API makes and
   keeps them either way ([your own clearinghouse connection](send-claims-through-your-own-clearinghouse.md)).
3. **Make each day's claims at**: the time the API makes the day's claims for the procedures completed that day (7:00 PM unless changed).
4. **Save**. The API changes the setting, and refuses while claims work is under way there (claims queued or held, deliveries not
   finished, a report import): the window says what is under way and keeps the old value. After a change, restart Open PMS on every
   computer.

With the API serving claims, the list shows only **OpenPMS API**, and **Add** and **Automatic Report Settings** are hidden: the API
imports every report. The design: [claims-move-program.md](../specs/claims-move-program.md).

![Clearinghouses with the Claims group under the list](../screenshots/howto-clearinghouses-claims.png)

## Every day

- **Send Claims** as before. The API's acknowledgement (999 or TA1) comes back at once and shows with the batch. If the API refuses the
  batch or cannot be reached, the claims stay unsent and the message says why.
- **Get Reports** as before (or the automatic retrieval). Each report is imported as it comes; one that cannot be imported is tried again
  next time. No report folder is needed for this connection. When the API imports the reports itself (its report import and ERA posting),
  Get Reports says so and fetches nothing, and Clearinghouses says under **Automatic Report Settings** that those settings are for the other
  clearinghouses; no computer has to retrieve this connection's reports. When the API offers its event stream, the computer that retrieves claim reports picks up each report as soon as the API has
  it, without waiting for the interval; Claims to Send and Payers show the API's changes while they are open. **Refresh** and **Get
  Reports** stay for when the stream is down.
- **Eligibility** from the insurance plan (**Request** under **Request Electronic Benefits**): a window waits for the payer's answer, which usually takes
  under a minute. **Cancel** stops waiting; the answer then comes with the next Get Reports and is kept with the request in the plan's
  eligibility history.
- **Batch insurance verification** is done by the API's own job; the program sends none of its own while the API is the eligibility
  clearinghouse. The job runs daily at the **Ins Verify Batch** times of **Setup** > **Advanced Setup** > **Scheduled Processes**, and
  Workflow Setup turns it on or off ([the insurance check's times](use-the-workflow-window.md#the-insurance-check-runs-at-the-practices-times)).

## Attachments

The files attached to a claim go to the payer with it.

1. Open the claim, then the **Attachments** tab. Its **NEA/Manual** page is the one used; **DentalXChange** and **EDS** are greyed out.
2. Under **Attached Files**, click **Add** and choose the images or files in **Attach Files** ([how-to](attach-images-to-a-claim.md)):
   JPEG, PNG, BMP or GIF pictures go as they are; a PDF or TIFF goes as its pages, one picture a page, until the API prints PDF pages
   itself; a Word document is refused (save it as a PDF in Word). On a secondary claim,
   **Primary EOB** attaches the primary insurance's EOB pages ([how-to](attach-images-to-a-claim.md#attach-the-primary-insurances-eob-to-a-secondary-claim)),
   as a PDF or a picture: the API sends it as the claim's EOB, and finds the EOB itself when none is attached.
3. Leave **Electronically** chosen. The **Attachment ID Number** is filled in by Open PMS (`OPMS` and the claim number); there is
   nothing to type.
4. **Save** and send the claim as usual. A faxed claim's images go by mail.

An image added from the patient's radiographs tells the payer it is a radiograph, so there is no need to type a radiograph count for it.
If a claim's attachments are set to **By Mail** but its payer takes them electronically, **Send** names the claims and asks whether to
send them by mail anyway: choose **No**, open each claim, choose **Electronically** and send again.

Counts and boxes (radiographs, EoB, narrative, perio chart) are still sent separately, as the page says. **Send Claims** warns about a
claim with a file attached that the API cannot print (a secondary claim's EOB, a file named `PrimaryEOB_` or with the word EOB in its
name, only when the API cannot send it, such as a TIFF), and, in its **Warnings** column, about what the payer requires for the claim's
procedures that the claim does not show, e.g. "Payer requires radiographs for D2740". Add what is missing (the images, a count, a box or
the narrative) and validate again, or send it as it is: a warning never stops the send. The requirements are the ones the practice keeps
for its payers in the OpenPMS API; a payer with none gives no warning.

![Edit Claim's Attachments tab for a fictional claim through the OpenPMS API: two images attached, the attachment ID made by Open PMS](../screenshots/howto-claim-attachments-openpms-api.png)

### Attachments chosen when the procedure is completed

When the OpenPMS API serves procedure attachments, the provider chooses a procedure's pictures and narrative as it is completed, and the
claim made later carries them.

1. The provider sets the procedure complete (Chart's **Set Complete**, **Edit Procedure**, or the appointment's **Set Complete**). If a
   payer of the patient needs pictures or a narrative for its code, **Attachments for the Claim** opens. It opens only for the user linked
   to the procedure's provider, and only for procedures billed to insurance; anyone else is asked nothing.
2. Procedures on the same tooth (or area) done the same day share one row, such as a crown and its build-up on tooth 3: one choice of
   pictures and one narrative for both. To choose for each one, tick **Separately for each procedure** under the list; clear it to share
   again. Procedures that need nothing are not listed.
3. The line under the list says what the primary and secondary payers need, and what you have chosen ("Radiographs: 3 pictures ticked;
   Narrative: not written yet"). The pictures ticked (a tick in their corner) are the API's suggestions: the newest bitewing, periapical and
   panoramic of the tooth from the last 12 months. Click a picture to tick it or clear it; the picture under the mouse, or the one last
   clicked, shows large on the right. If there is no X-ray of the tooth from the last 12 months, the window says so: take one in Imaging,
   then click **Refresh**, which ticks the new X-ray where no picture was chosen.
4. Write the narrative in your own words if a payer needs one (its header says which); nothing is written for you. **Quick Paste**, or
   the box's right-click menu, inserts your saved phrases (the Claim category, as in Edit Claim's note); with spell check on, misspelled words are underlined.
5. Click **Complete**: every procedure of the row is completed. **Save Draft** keeps the choice for later, and anyone may save one for the
   provider; **Later** closes the window. A procedure not completed waits for its provider. If the OpenPMS API refuses one of the row, the
   window says which and why, and the row splits to show each one's state.

A claim made afterwards for these procedures gets the completed pictures as its attachments and the narratives as its narrative, once, as it
is made (a narrative shared by a row is on the claim once). A preauthorization gets nothing. Change them in Edit Claim as usual.

![Attachments for the Claim for a fictional patient: a crown and its build-up on tooth 3 sharing one row, the suggested bitewing, periapical and panoramic ticked, a periapical previewed](../screenshots/howto-procedure-attachments.png)

The design is [procedure-attachments-flow.md](../specs/procedure-attachments-flow.md).

## Claims to send

Until the practice trusts how the API enters claims on a payer's website, each such claim waits for a person to send it.

1. **Manage** > **Send Claims**, then **Claims to Send** in the toolbar. **Show** is **Held**. With
   clinics, a user who is limited to certain clinics sees the claims of these clinics, as in Insurance Claims.
2. Select a claim and click **Send** to send it the way the payer takes it, **Send by Mail** to have it printed with the day's
   mailings instead, or **Send by Fax** to fax it. Send by Fax is enabled when the payer has a claims fax number; it faxes once the
   OpenPMS API sends faxes for the practice (its own setting, `API_FAX=send`), and until then a click says so and sends nothing.
3. **Show** > **Failed** lists the claims that could not be sent, with the reason: first, in Open PMS's words, what kind of failure it was
   (the payer's site was down, the payer refused it, it may be with the payer, the site needs a person, the OpenPMS API could not work the
   site or its sender failed) and whether it goes again by itself (when the site is back, once that is fixed, or after a restart), then the
   OpenPMS API's own reason. A claim that may be with the payer never goes again by itself: see
   [below](#a-claim-that-may-be-with-the-payer). A held claim waiting for its procedures' attachments says
   so too. One that goes again by itself needs nothing from you. Retry the others as below: Retry sends the claim again **as it was
   sent**. If you changed the claim since, open it (double-click) and press **Send Now**, or **Send Later** to send it from Insurance
   Claims (see [A claim's delivery](#a-claims-delivery)). A failed claim
   sent again since shows **Sent again** in the State column and is not retried.

![Claims to Send showing Held: three fictional claims waiting for staff to send them](../screenshots/howto-held-claims.png)

### Retry a failed claim

1. In Claims to Send, **Show** > **Failed**, and select the claim.
2. Click **Retry...** to send it again the way it went, **Retry by Mail...** to have it printed with the day's mailings instead, or
   **Retry by Fax...** to fax it. Retry by Fax is shown only when the payer's fax channel can take claims now.
3. Open PMS reads the claim's delivery again and asks first, showing why it failed (the kind of failure, as in the list, then the OpenPMS
   API's words) and each part of the delivery.
   - When the API knows the payer does not have the claim (it never went, or the payer refused it), the question says so; **Yes** retries.
   - When the payer may already have it (for example, the payer's site stopped answering after the claim was entered), the question
     starts with a warning: "The payer may already have this claim. Sending it again could reach the payer twice. Ask the payer
     first." Its default answer is **No**. See [A claim that may be with the payer](#a-claim-that-may-be-with-the-payer) first.
4. The claim leaves Failed and is marked Sent, dated today, as Send Claims marks it (a claim retried by mail is marked when its mailing is
   printed). If someone retried it meanwhile, or the payer cannot take it that way, the window says so in the API's words.

Retrying needs the Claim Send permission.

![Claims to Send showing Failed: a fictional failed claim selected, with Retry, Retry by Mail and Retry by Fax](../screenshots/howto-claims-retry.png)

### Print the claims to mail

A claim sent by mail (by the payer's choice, or with Send by Mail) waits in **To mail** until staff print and mail it.

1. In Claims to Send, **Show** > **To mail**: each packet with what it holds and its pages, Waiting or Printed.
2. Choose where the address labels go in **Labels** (**With each packet**, **On a label sheet** or **None**), then **Print**: the selected
   packets, or every waiting one when none is selected. The packets open in the print preview; **Print...** prints them.
3. Close the preview. Answer **Yes** to "Did every packet print?" to record them as printed and mailed today; each claim is then recorded
   as printed in its history, as Print in Insurance Claims does. **No** leaves them waiting.
4. For a packet mailed another day, or with a tracking number: answer **No**, then select the packets and click **Mark Mailed...**: the
   date (today) and, if there is one, the tracking number. Mark Mailed also records a packet left **Printed**.

**View** shows one packet again, to reprint it. **Cancel Mailing...** drops a packet that will not be mailed (for example, it was sent
another way), with the reason.

![Claims to Send showing To mail: three fictional packets, two waiting and one printed](../screenshots/howto-claims-to-mail.png)

## A claim that may be with the payer

Sometimes the payer's site stops answering after the claim was entered. Then nobody knows yet whether the payer has it, and a payer's site can take a day or more to list a claim. **Not listed does not
mean that the payer does not have it.** Sent twice, it can be refused as a duplicate, or be paid twice and asked back.

- **"Don't send it again. It is being looked for on the payer's site":** the OpenPMS API looks for it several times over some days. Wait. When it finds the claim, the claim shows **Delivered**.
- **"Not found on the payer's site in 3 days"** (or nobody could look): call or write to the payer. Send the claim again only when the payer says that it does not have it.

Open PMS warns before such a claim goes out again, whichever way: Edit Claim (Send, Resend, Send Now, Send Later, Print), Send E-Claims and Print in Insurance Claims, and Retry in Claims to Send. The
warning names each claim, and its default answer is **No**. It never sends one by itself. In Insurance Claims, **No** sends nothing and leaves the other claims selected for the next click.

![The warning before claims that may be with the payer are sent again (fictional patients and payers)](../screenshots/howto-claim-may-be-with-payer.png)

## A claim's delivery

A claim sent through the OpenPMS API shows **Sent** as soon as the API takes it; the API then delivers it, holds it for a person, queues
it for mail, or fails it. **Edit Claim** shows where it is in its **Delivery** row, under Date Sent: **Held**, **Failed** with the reason,
**To mail**, **Sending**, **Delivered** (with the payer's claim number when there is one), **Mailed** or **Cancelled**. Seeing it needs the
Claim Send or Claim View permission.

- **Claims to Send** (for a held, failed or to-mail claim) opens that window on the list holding the claim.
- **Send Now** and **Send Later** (on a failed claim; Claim Send permission) quote the reason and ask first: if the claim is on the
  payer's site already, do not send it again. Both send the claim as you have it in the window now, with your changes, never the failed
  copy.
  - **Send Now** saves the claim and sends it at once, as **Send** does.
  - **Send Later** sets Claim Status to Waiting to Send; click **Save**, then send or print the claim from Insurance Claims as usual.

  The security log records which delivery failed.
- Changing Claim Status from Sent to Waiting to Send, **Resend** and **Send** ask first while the claim is held, waiting to be mailed or
  being sent, so the payer does not get two copies: for a held claim **Yes** opens Claims to Send and **No** changes it anyway; for a claim
  to mail **Yes** cancels the mailing and goes on.

### In the Account

The Account's list shows the same without opening the claim. It opens as before and fills in a moment later, and it changes by itself when a claim arrives.

![The Account's list with claims that were delivered and that failed (fictional patient and payer)](../screenshots/howto-account-claim-delivery.png)

- **Delivered**, with the payer's claim number: the payer has the claim.
- **Failed:** open the claim for the reason and for **Send Now** and **Send Later**.
- **Failed: check with the payer before resending:** the payer may have the claim already. Sent again unchecked, it could be there twice.
- **May be with the payer: don't send it again:** it is being looked for on the payer's site ([what to do](#a-claim-that-may-be-with-the-payer)).
- **Failed: tried again automatically:** nothing to do.
- **Waiting to Send (may be with the payer: don't send it)** and **Waiting to Send (check with the payer first):** somebody set it back to Waiting to Send, but the payer may have it.
- **Waiting to Send (last try failed):** the last try did not reach the payer, or the payer refused it; it waits for you to correct or send it.
- **Sent:** everything else. Statements and other papers for patients always say **Sent**.

### In Outstanding Insurance Claims

**Outstanding Insurance Claims** (**Reports** > **Standard**, or **Outstanding Claims** in Send Claims) has a **Delivery** column: **Held**, **Failed**, **To mail**, or **Unknown** when the
API did not answer (hover over the cell for why); blank otherwise. A practice that chose its own columns adds it in **Setup** >
**Display Fields** > **Outstanding Ins Report**.

![Edit Claim of a fictional claim whose delivery failed: the Delivery row with the reason, Claims to Send, Send Later and Send Now](../screenshots/howto-claim-delivery-failed.png)

## Payers

**Setup** > **Family / Insurance** > **Payer IDs** (or **Clearinghouses** > **Payers**) opens **Clearinghouse Payers**, the one list of
payers while the OpenPMS API is the dental clearinghouse: the payers the API knows, their payer IDs, carriers and the ways it reaches each.
Changing a payer needs the Carrier Edit permission.

- To find a payer, type part of its name in **Search** and press Enter (or **Refresh**).

- To let a payer's claims go on their own, click its **Send Claims Automatically** cell (an X means automatic). The column is empty for
  payers whose claims are not entered on their website.
- **Edit** (or a double-click) opens the payer: its carriers (**Choose...**), the **Claims fax number** (ten digits), the **Claims mailing
  address**, the **Channel order** (Up and Down: which way is tried first), the **Tax ID** and notes. **Channels** shows each way to reach
  the payer as the API reports it. A payer the API made keeps its name and payer IDs.
- **A payer with carriers takes its claims address and tax ID from them.** Edit Payer shows both read only, as the OpenPMS API uses them;
  **Edit Carrier...** opens the carrier each comes from, to change it there. After choosing other carriers, the ones in use are shown once
  the payer is saved. A claim is mailed to its own carrier's address. The lines under **Carriers** say that
  claims follow the electronic ID on each claim, and which carriers' claims are printed in the office (Edit Carrier's **Send
  Electronically**). Only a payer with no carrier has its address and tax ID typed in Edit Payer; choosing carriers for one asks first,
  then clears them (copy anything still needed into Edit Carrier).
- **Edit Carrier** has the carrier's **Tax ID** (nine digits, 00-0000000), and under **Send Electronically** a line saying where its
  electronic claims go, with **Payer...** to open the payer that serves it.
- **Medicaid payer** in Edit Payer marks the payer's IDs as Medicaid: its claims then carry the billing and treating providers' Medicaid
  IDs. The **Medicaid** column shows it. A Medicaid payer needs a payer ID.
- **Add** adds a payer the clearinghouse does not know, reached by fax or mail: its name, payer IDs, carriers, fax number or address.
- **Other clearinghouses' payer IDs...** (shown when a medical or eligibility clearinghouse other than the API is set as a default) opens
  the Payer IDs list those clearinghouses use.

To give a carrier its electronic ID, click **Search IDs** in the insurance plan: Clearinghouse Payers opens to pick from. Select the payer
and click **OK** (or double-click it); a payer with more than one payer ID asks which. The payer's name then shows beside the ID. An ID
the list does not have can still be typed: the API adds its payer when the first claim is sent. If the API does not answer, **Use the
Payer IDs list** picks from the Payer IDs list instead.

![Clearinghouse Payers: fictional payers, one sending claims automatically](../screenshots/howto-clearinghouse-payers.png)

![Edit Payer: a fictional payer the practice added, reached by fax and mail, marked as a Medicaid payer](../screenshots/howto-payer-edit.png)

![Edit Payer: a fictional payer with three carriers; its address and tax ID come from them, each with Edit Carrier...](../screenshots/howto-payer-carriers.png)

![Edit Carrier: a fictional carrier's Tax ID, and the line under Send Electronically with Payer...](../screenshots/howto-carrier-payer.png)

![Clearinghouse Payers opened from Search IDs: OK picks the selected payer's ID](../screenshots/howto-payer-pick.png)

Reference: [the design](../specs/clearinghouse-openpms-api.md), [port note CH-API](../port-notes/CH-API.md); held claims:
[design](../specs/held-claims.md), [port note HELD-CLAIMS](../port-notes/HELD-CLAIMS.md), [port note HELD-FAX](../port-notes/HELD-FAX.md);
the claims to mail: [design](../specs/clearinghouse-followups.md#4-ch-mail-the-mailings-to-print-in-claims-to-send),
[port note CH-MAIL](../port-notes/CH-MAIL.md); the payers: [design](../specs/clearinghouse-followups.md#5-ch-payers-the-payers-settings-and-payers-the-practice-adds),
[port note CH-PAYERS](../port-notes/CH-PAYERS.md); one payer list: [design](../specs/consistency-fixes.md#5-f10-one-payer-list-clearinghouse-payers-payers-one),
[port note PAYERS-ONE](../port-notes/PAYERS-ONE.md); the address and tax ID from the carriers:
[design](../specs/consistency-fixes.md#2-f2-the-carrier-is-the-one-place-for-a-payers-address-and-tax-id-ch-payercarrier),
[port note CH-PAYERCARRIER](../port-notes/CH-PAYERCARRIER.md);
attachments: [design](../specs/clearinghouse-followups.md#9-ch-attach-claim-attachments), [port note CH-ATTACH](../port-notes/CH-ATTACH.md);
attachments chosen at completion: [design](../specs/clearinghouse-automation-program.md#d-the-attachment-prompt-when-a-procedure-is-completed),
[port note CH-AUTO-3](../port-notes/CH-AUTO-3.md);
a claim's delivery: [design](../specs/consistency-fixes.md#1-f1-a-claims-delivery-state-in-edit-claim-and-the-outstanding-claims-ch-delivery),
[port note CH-DELIVERY](../port-notes/CH-DELIVERY.md).
