# Set up the OpenPMS API on a computer

Tell a computer where the practice's OpenPMS API server is, and check that the two can talk. The address is a connection setting of the
computer, set where its database connection is set: on the setup package's connection page, or in the connection settings tool. Once it is
set, the CRM uses it for users with Communication Contacts ([the CRM](use-the-crm.md)), Front Desk Devices and the PINs for the shared
devices use it ([manage the front desk devices](manage-front-desk-devices.md)), and so do the Workflow window ([see and set up the
practice's workflow](use-the-workflow-window.md)) and a clearinghouse set to the API ([send claims through the OpenPMS
API](send-claims-through-the-openpms-api.md)). Routine maintenance works only through the API ([below](#parts-of-the-program-that-use-the-api)).
With no address set, those parts cannot be used, and everything else works as before.

![The connection settings tool's OpenPMS API section after a successful Test API](../screenshots/howto-openpms-api-connection-settings.png)

## Before you start

- The computer is set up for the database with a **client certificate** and the **office CA** (a file, or in a Windows domain the one
  Group Policy puts on the computer; [database connection security](../admin/db-connection-security.md)): the API connection uses the
  same certificate and CA, and no other setting.
- The API server's own certificate is issued by the office CA and names the server as you will type it.
- Windows 11 or Windows Server 2022 or later: the API connection uses TLS 1.3 only.
- You are a Windows administrator on the computer (the setup package and the connection settings tool need one).

## When you install

On the setup package's **Database connection** page, type the server's name and port in **OpenPMS API address (optional)**, for example
`pms.example.com:8443` (no `https://`; port 443 when you give none). A silent install takes `/APIADDRESS=pms.example.com:8443`. Leave
it blank to keep the API off; an upgrade keeps the address the computer has.

## Later, or to test it

1. Run `OpenPmsDentalDbSettings.exe` in the program folder as an administrator.
2. In **OpenPMS API**, check the certificate: the box shows this computer's client certificate by its SHA-256 fingerprint. The API's
   administrator registers that fingerprint as the office's workstation client (one registration covers every computer that shares the
   certificate); you can copy it from the box.
3. Type the address in **Address**.
4. Click **Test API**. It connects with TLS 1.3 and both certificates and asks the API for its health; nobody needs to be signed in. The
   status line shows that the API answers, or what failed: no certificate set or found, the server's certificate refused and why, the server
   not answering, this computer's certificate not accepted or not registered with the API, or a part the API needs that is down.
5. Click **Save**. The address goes into this computer's `FreeDentalConfig.xml` beside the database connection; start Open PMS again for
   it to take effect. An empty address turns the API off.

Without the window (a script): `OpenPmsDentalDbSettings.exe /silent /apiaddress=pms.example.com:8443`, or `/silent /apioff` to remove it.

Once a user has signed in and the program has an API session, **Help** > **About** shows what the server serves, read-only.

## Parts of the program that use the API

Some parts of the program read and write their data only through the OpenPMS API (now: routine maintenance, e-mail and the communication opt-outs, recalls, statements and aging, and Merge Patients). The release that moves a part
to the API uses it on every computer from then on; there is nothing to turn on.

1. Before updating the computers to such a release, update the OpenPMS API to the release that serves that part (its release notes list
   the database permissions it needs).
2. Make sure every computer has the API's address and its certificate (above).
3. Update the computers. One still on an earlier release cannot open the database until it is updated, so it never writes that part's
   data itself.

On a computer without an API address, or while the API is not answering, that part cannot be used: its windows say why and offer
**Retry** where it helps. Nothing is written to the database instead. **Help** > **About** lists the parts that use the API.

A signed-in user's API session lasts at most 12 hours, and ends sooner when nobody uses the computer for the practice's
log-off-after-inactivity. Then the program says "The connection to the OpenPMS API timed out; it reconnects when you use the program."
and opens a new session for the same user at their next key press or mouse move; nobody needs to restart. A session an administrator
ended stays ended until the user logs off and signs in again.

Reference: [the program's API mode](../specs/openpms-api-mode.md), sections 3.4, 3.9, 3.13 and 3.14.
