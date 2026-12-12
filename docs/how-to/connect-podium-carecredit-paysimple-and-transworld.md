# Connect Podium, CareCredit, PaySimple and Transworld

The OpenPMS API does these vendors' work for the practice: it sends Podium's review invitations, opens CareCredit's pages and checks
their results, checks PaySimple's ACH payments, and sends Transworld the placements and account updates. Their passwords and keys are kept
in the API only. Each link is off until the practice turns it on. Before you start, the program must be connected to the API
([Set up the OpenPMS API](set-up-the-openpms-api.md)).

Open each one from **Setup > Program Links** (double-click the link). Entering a credential needs the Manage High Security Program
Properties permission.

## Podium

![Podium Setup with a fictional integration name and location](../screenshots/howto-podium-setup.png)

1. Enter the **Integration name** and **Location ID** Podium issued the practice. Both are required; the link is not used until they are
   set.
2. Type the **API Token** and click **Save**. The box stays empty afterwards; the text beside it says **Set** and the date.
3. Choose the triggers and the minutes after them, and tick **Enabled**.

## CareCredit

![CareCredit Setup with fictional connection values](../screenshots/howto-carecredit-setup.png)

1. Fill in **Connection** with the values from Synchrony's implementation guide, including the **Partner code** Synchrony issued the
   practice (required).
2. Type the **Client ID** and **Client secret**, then click **Test connection**. Save once the test passes; both boxes then show
   **Set**. If you changed an address or path, save before testing.
3. Enter the merchant numbers and tick **Enabled**. The API runs the QuickScreen batch and the result checks at the times shown.

## PaySimple

1. Enter each clinic's user name and key and click **Test**, then **Save**. The program keeps its own copy for charges at the desk; the API
   gets one for the ACH checks.
2. **Check ACH statuses now** asks the API to check every unsettled ACH payment; its summary appears when the check ends. A returned
   payment raises an alert in **Alerts** that opens the payment.

## Transworld

![Transworld Setup with fictional SFTP values](../screenshots/howto-transworld-setup.png)

1. Choose the clinic and fill in the services, the SFTP address, port and username, and the client IDs.
2. Type the **Password** and click **Test connection**. The test uses the saved settings, so save a changed address first.
3. Set the **Send time** and **Repeat Every**: the API sends the account updates then. Tick **Enabled** and click **Save**.

The A/R Manager's **Send** and **Update Status** go through the API too. If the API does not offer a link yet, its actions say the API
must be updated.

## Name the program in HL7 messages

![HL7 Defs with the sending application](../screenshots/howto-hl7-sending-application.png)

HL7 messages name **Open PMS** as their sending application. If an interface expects another name, change **Sending application** in
**Setup > Advanced Setup > HL7** and click **Save** (up to 20 characters, none of `| ^ ~ \ &`).

Reference: [od-service-jobs-api.md](../specs/od-service-jobs-api.md), section 5; port note [OS-VENDOR](../port-notes/OS-VENDOR.md).
