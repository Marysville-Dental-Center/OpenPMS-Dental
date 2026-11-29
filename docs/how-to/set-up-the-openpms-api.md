# Set up the OpenPMS API on a computer

Tell a computer where the practice's OpenPMS API server is, and check that the two can talk. This version of Open PMS sends nothing to
the API but this check: no part of the program uses the API yet. With no address set, the program works exactly as before.

The picture of this window waits for a connected desktop (the window is drawn with WPF); it is made by the opt-in test
`ApiSetupWindowGallery.HowToScreenshot_OpenPmsApiSetup` ([how screenshots are made](../screenshots/README.md)).

## Before you start

- The computer is already set up for the database with a **client certificate** and the **office CA**
  ([database connection security](../admin/db-connection-security.md)): the API connection uses the same certificate and CA, and no
  other setting.
- The API server's own certificate is issued by the office CA and names the server as you will type it.
- Windows 11 or Windows Server 2022 or later: the API connection uses TLS 1.3 only.
- You are signed in with the **Security Admin** permission. Saving also needs a Windows administrator (Windows asks).

## Set the address

1. Open **Setup** > **OpenPMS API**.
2. Check **Certificate**: it shows this computer's certificate by its SHA-256 fingerprint. The API's administrator registers that
   fingerprint as the office's workstation client (one registration covers every computer that shares the certificate).
3. Type the server's name and port in **Address**, for example `pms.example.com:8443` (no `https://`; port 443 when you give none).
4. Click **Test**. It connects, opens a session for you, reads the server's capabilities and ends the session. **Result** shows the
   server's name and version, the specification version it implements, the practice's time zone, and which areas of this version use the
   API (none yet), or what failed: no certificate, the server's certificate refused and why, the server not answering, or the certificate
   not registered with the API.
5. Click **Save** and allow the Windows prompt. The address goes into this computer's `FreeDentalConfig.xml`; start Open PMS again for it
   to take effect. An empty address turns the API off.

To set the address without the window (an installer, a script), run the connection settings tool as an administrator:
`OpenPmsDentalDbSettings.exe /silent /apiaddress=pms.example.com:8443`, or `/silent /apioff` to remove it.

Reference: [the program's API mode](../specs/openpms-api-mode.md), sections 3.4 and 3.9.
