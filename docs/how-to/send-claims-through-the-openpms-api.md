# Send claims and check eligibility through the OpenPMS API

Make the practice's OpenPMS API its clearinghouse: Open PMS sends claim batches to it, gets the payers' reports (999, 277, 835) from it and
asks it for eligibility. Staff keep the screens they know: **Send Claims**, **Get Reports**, eligibility from the insurance plan and ERAs in
Manage. There is no login or password to set: each computer uses its own connection to the API.

![Edit Clearinghouse with OpenPMS API chosen: the receiver fields filled, the line naming this computer's API connection](../screenshots/howto-clearinghouse-openpms-api.png)

## Before you start

- Each computer that sends claims or checks eligibility has the API's address ([set up the OpenPMS API](set-up-the-openpms-api.md)).
- The API offers the clearinghouse. If it does not, Send Claims says so and sends nothing.

## Set it up

1. **Setup** > **Family/Insurance** > **Clearinghouses**, then **Add** (or double-click the clearinghouse to change).
2. In **Comm Bridge**, choose **OpenPMS API**. The login, password and folders disappear; empty receiver fields get `ZZ` and `OPENPMSAPI`.
3. In **Format**, choose `x837D_5010_dental` (or `x837_5010_med_inst` for medical claims).
4. Fill the sender fields as for any clearinghouse, and keep them the same once claims are sent: unsolicited 835s go to the sender of the
   latest batch.
5. Check the line under the X12 fields: it names this computer's API connection.
6. **Save**. In the Clearinghouses list, select it and click **Dental** under **Set Default**, and **Eligibility** to use it for
   eligibility too.

A claim to a payer the API reaches through the payer's website waits until a person sends it: see [Held claims](#held-claims).

## Every day

- **Send Claims** as before. The API's acknowledgement (999 or TA1) comes back at once and shows with the batch. If the API refuses the
  batch or cannot be reached, the claims stay unsent and the message says why.
- **Get Reports** as before (or the automatic retrieval). Each report is imported as it comes; one that cannot be imported is tried again
  next time.
- **Eligibility** from the insurance plan (**Request** under **Request Electronic Benefits**): a window waits for the payer's answer, which usually takes
  under a minute. **Cancel** stops waiting; the answer then comes with the next Get Reports and is kept with the request in the plan's
  eligibility history.
- **Batch insurance verification** is done by the API's own job; the program sends none of its own while the API is the eligibility
  clearinghouse.

## Held claims

Until the practice trusts how the API enters claims on a payer's website, each such claim waits for a person to send it.

1. **Manage** > **Send Claims**, then **Held Claims** in the toolbar.
2. Select a claim and click **Send** to send it the way the payer takes it, **Send by Mail** to have it printed with the day's
   mailings instead, or **Send by Fax** to fax it. Send by Fax is enabled when the payer has a claims fax number; it faxes once the
   OpenPMS API sends faxes for the practice (its own setting, `API_FAX=send`), and until then a click says so and sends nothing.
3. **Show** > **Failed** lists the claims that could not be sent, with the reason. They are never sent again from here: read the reason,
   look for the claim on the payer's site first, and if it is not there send it another way (print it from Insurance Claims).

![Held Claims: three fictional claims waiting for staff to send them](../screenshots/howto-held-claims.png)

To let a payer's claims go on their own: **Setup** > **Family/Insurance** > **Clearinghouses** > **Payers**, and click the payer's
**Send Claims Automatically** cell (an X means automatic). The column is empty for payers whose claims are not entered on their website.

![Clearinghouse Payers: one fictional payer set to send claims automatically](../screenshots/howto-clearinghouse-payers.png)

Reference: [the design](../specs/clearinghouse-openpms-api.md), [port note CH-API](../port-notes/CH-API.md); held claims:
[design](../specs/held-claims.md), [port note HELD-CLAIMS](../port-notes/HELD-CLAIMS.md), [port note HELD-FAX](../port-notes/HELD-FAX.md).
