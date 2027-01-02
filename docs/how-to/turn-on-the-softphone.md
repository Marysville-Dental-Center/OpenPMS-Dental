# Turn on the softphone

Place and answer the office's phone calls in Open PMS - Dental: a softphone on each workstation that registers with the office's phone
system (any phone system that accepts a third-party SIP device) and rings with the other workstations on an incoming call.
It is off until it is turned on, workstation by workstation. Design: [specs/crm.md](../specs/crm.md), section 4.1.

## In the phone system

1. Create **one third-party SIP device for each workstation** (the phone system's "add a third-party device" or "SIP device"). Each gives a SIP server, a
   port, a user name and a password of its own.
2. Put those devices in a **ring group** that the office's incoming calls go to, so every workstation rings together; the first to answer
   takes the call.
3. Check that the phone system offers G.711 or G.722. For encrypted calls it must offer TLS for the signalling and SRTP for the voice;
   without them the softphone works unencrypted.

(A phone system that lets several computers register the same device works too: give every workstation the same user name and password.)

## Turn it on at a workstation

1. Start Open PMS - Dental **as an administrator** on that workstation (the settings are saved in the program folder, which only
   administrators may change), and log in with a user who has the Setup permission.
2. Open **Setup** > **Manage** > **Softphone**.
3. Tick **Softphone on**. Type the **SIP server**, choose the **Transport** and type this workstation's device's **User name** and
   **Password**.
   - **Transport:** TLS (encrypted) is preferred; choose TCP or UDP if the phone system offers no TLS to third-party devices (the port
     follows the transport).
   - **Encrypted calls (SRTP):** **Off** is the default. With the transport TLS, choose **Optional** to encrypt the call's sound where the
     phone system offers it; a call without it still works. Over TCP or UDP, Optional does the same as Off.
     **Required** refuses every call the phone system makes without SRTP; use it with TLS, because over TCP or UDP the key of the
     encryption can be read on the network.
4. Click **Test**. "Registered: the phone system accepted the account." means the settings work; otherwise the line says what the phone
   system answered: a wrong user name or password, no answer, or that the TLS connection failed (then check the certificate, below, or
   choose TCP or UDP).
5. Click **OK**. The softphone starts, and the main menu gets a **Phone** item.

![The Softphone Settings window with a fictional phone system](../screenshots/howto-softphone-settings.png)

The password is saved protected for this computer (Windows DPAPI), never in plain text and never in the database. Repeat on every
workstation, each with its own device.

**The phone system's certificate (TLS):** it must be trusted by Windows: a certificate from a public authority, or the phone system's own
certificate imported into the computer's **Trusted Root Certification Authorities**. A wildcard certificate is refused, and a server typed
as an IP address needs a certificate that names that address. Turning **Check the phone system's certificate** off works with any
certificate, but then a machine in the middle of the network could read the call's keys.

The setup lets incoming calls through Windows Defender Firewall: its rule **Open PMS - Dental softphone** allows the program on private
and domain networks, never public ones. Where a policy manages the firewall and the rule could not be added, Windows asks the first time
whether Open PMS - Dental may accept connections: allow it on the office's network, or incoming calls cannot reach the workstation.

## Calls

- **Phone** in the main menu opens the softphone: type a number or use the dial pad, then **Call**. During a call the dial pad sends tones;
  **Hold**, **Mute**, **Transfer** (to the number in the box) and **Hang up** act on the call. The microphone and speaker are each user's own
  choice, under **Audio**.
- An incoming call shows its number (and the name the phone system sends) on every workstation the ring group rings: **Answer**, or
  **Decline** here. With the OpenPMS API's CRM, it also shows who is calling, and the calls are recorded in the CRM:
  [See who is calling](see-who-is-calling.md).
- Emergency calls are dialled like any number; their routing and location are the phone system's and its carrier's.
- Every window that shows a phone number can call it: [Call a number from any window](call-a-number-from-any-window.md). The **Dial prefix**
  in Setup > Manage > Softphone (digits before an outside number, such as 9) is kept for the workstation in the OpenPMS API.

![The softphone during a call](../screenshots/howto-softphone.png) ![An incoming call](../screenshots/howto-softphone-incoming.png)

## Turn it off

**Setup** > **Manage** > **Softphone**, untick **Softphone on**, **OK**. The softphone unregisters at once; when the program closes it always does.

The pictures are drawn by the opt-in test `SoftphoneWindowTests.HowToScreenshots_Softphone` ([how screenshots are made](../screenshots/README.md)).
