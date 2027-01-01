# Set up e-mail through the OpenPMS API

The practice's OpenPMS API sends and receives every e-mail address's mail and keeps its password or sign-in, so every computer sends the
same way and the inboxes are checked even when no one has the program open. Setting up an address needs the Setup permission.

![Edit Email Address with Gmail chosen: signed in through the OpenPMS API](../screenshots/howto-email-address.png)

## Add an address

1. **Setup** > **Manage** > **E-mail** (the Email Addresses window), then **Add** (or double-click an address to change it).
2. Type the user name, the sender address, and the outgoing and incoming servers and ports, as before.
3. Choose how the address signs in:
   - **Password**: type it and click **Save**. The password goes to the OpenPMS API and is never shown again; beside the box the window says
     whether one is stored, or that the mail server refused it. Type a new one only to change it: an empty box keeps the stored one.
     The window can ask for the password again when you save.
   - **Gmail (OAuth)** or **Microsoft 365**: click **Authorize...** (Gmail) or **Sign in...** (Microsoft 365). Your web browser opens the provider's sign-in page; sign in as the mailbox
     and allow access. The window then says **Signed in as** the mailbox. If the OpenPMS API asks for a device code instead, the window
     shows the code and the address to type it at. **Sign Out** ends the sign-in at the API.
4. Gmail needs the practice's Google OAuth client once: **Setup** > **Program Links** > **Gmail API**, with its client ID and secret. The
   secret goes to the OpenPMS API; the window only shows that one is stored.

In **Email Addresses**, the number of minutes says how often the OpenPMS API checks every inbox for new mail.

## Read the inbox

**Email Inbox** asks the OpenPMS API for new mail when it opens and when you click **Refresh**; mail the API's own checks bring in appears
while the inbox is open. Mark read or unread, change a message's patient, hide and delete as before.

## Recall and confirmation e-mails: the unsubscribe page

Every recall and confirmation e-mail links to the practice's unsubscribe page, so a patient can stop them. Until the page is set, the Recall
and Confirmation Lists send no e-mail and say so.

![Setup > CRM: the Email group with the practice's unsubscribe page](../screenshots/howto-email-unsubscribe-page.png)

1. **Setup** > **CRM**. Under the communication settings the OpenPMS API keeps, select **Email** > **Unsubscribe page** and click
   **Edit...**.
2. Type the address of the page on the practice's website, for example `https://www.example.com/unsubscribe`, and click **Save**.

Before the lists send, **Patients Not E-mailed** shows the patients who will not be e-mailed and why (unsubscribed, do not contact, no
address); **Copy** puts the list on the clipboard. Close it, and the list asks whether to e-mail the others. Statements and the recurring charges' failure e-mail always go: they cannot be opted out.

## Direct messaging: certificates and trust anchors

![Register Certificate: the certificate the practice keeps for the address](../screenshots/howto-email-certificate.png)

1. In **Edit Email Address**, click **Certificate**. A new address is saved first.
2. Click **...** beside the file box, choose the .pfx or .p12 file your Direct provider gave you, type its password and click **Check**: the window shows what would be
   imported, and nothing is kept.
3. Click **Import**. The OpenPMS API keeps the certificate in the practice's key store for every computer; if it replaces one the practice
   already holds, the window asks first. The file and password are not kept.
4. Under **Trust anchor of your Direct provider**, choose your provider's anchor (a public certificate file) and click **Import...**.

A Direct message is encrypted or not sent at all. When one could not be sent and you click **Send** in its window, the program asks first, because ordinary e-mail is not encrypted.

See also: [the design](../specs/od-service-jobs-api.md#6-e-mail-the-inbox-checked-on-a-schedule),
[Set up the OpenPMS API on a computer](set-up-the-openpms-api.md).
