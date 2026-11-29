# Turn on the softphone

Place and answer the office's phone calls in Open PMS - Dental: a softphone on each workstation that registers with the office's phone
system (UniFi Talk, or any phone system that accepts a third-party SIP device), rings on an incoming call and calls out under the office's
extension. It is off until it is turned on, workstation by workstation. Design: [specs/crm.md](../specs/crm.md), section 4.1.

## What the phone system needs

One third-party SIP device for all the workstations (in UniFi Talk: **Add Third-Party Device**), which gives a SIP server, a port, a user
name and a password. Check on the phone system that:

- the device's credentials may be registered from several computers at once, each keeping its own registration, and an incoming call is
  offered to every one of them (every workstation rings; the first to answer takes the call);
- it offers G.711 or G.722;
- for encrypted calls, it offers TLS for the signalling and SRTP for the voice. With TLS, the phone system's certificate must be trusted by
  Windows: a certificate from a public authority, or the phone system's own certificate imported into the computer's **Trusted Root
  Certification Authorities**. A wildcard certificate is refused, and a server typed as an IP address needs a certificate that names that
  address. Turning **Check the phone system's certificate** off works with any certificate, but then a machine in the middle of the
  network could read the call's keys.

## Turn it on at a workstation

1. Start Open PMS - Dental **as an administrator** on that workstation (the settings are saved in the program folder, which only
   administrators may change), and log in with a user who has the Setup permission.
2. Open **Setup** > **Softphone**.
3. Tick **Softphone on**. Type the **SIP server**, choose the **Transport** (TLS is preferred; the port follows it), and type the **User
   name** and **Password** of the phone system's device.
4. Click **Test**. "Registered: the phone system accepted the account." means the settings work; otherwise the line says what the phone
   system answered (a wrong user name or password, no answer, or why the TLS connection failed).
5. Click **OK**. The softphone starts, and the main menu gets a **Phone** item.

![The Softphone Settings window with a fictional phone system](../screenshots/howto-softphone-settings.png)

The password is saved protected for this computer (Windows DPAPI), never in plain text and never in the database. Do the same on every
workstation that should ring; each one has the same account.

Windows Defender Firewall may ask, the first time, whether Open PMS - Dental may accept connections: allow it on the office's private
network, or incoming calls cannot reach the workstation.

## Calls

- **Phone** in the main menu opens the softphone: type a number or use the dial pad, then **Call**. During a call the dial pad sends tones;
  **Hold**, **Mute**, **Transfer** (to the number in the box) and **Hang up** act on the call. The microphone and speaker are each user's own
  choice, under **Audio**.
- An incoming call shows its number (and the name the phone system sends) on every workstation whose softphone is on: **Answer**, or
  **Decline** here (the other workstations keep ringing).
- Emergency calls are dialled like any number; their routing and location are the phone system's and its carrier's.

![The softphone during a call](../screenshots/howto-softphone.png) ![An incoming call](../screenshots/howto-softphone-incoming.png)

## Turn it off

**Setup** > **Softphone**, untick **Softphone on**, **OK**. The softphone unregisters at once; when the program closes it always does.

The pictures are drawn by the opt-in test `SoftphoneWindowTests.HowToScreenshots_Softphone` ([how screenshots are made](../screenshots/README.md)).
