# Manage the front desk devices and PINs

Enroll the practice's shared tablets, keep track of them, set their timeouts and lockout rules, and give each staff member a PIN for them.
The devices belong to the practice; a PIN belongs to the person and works on every shared device. The OpenPMS API keeps all of it; the
program shows it and changes it.

![Setup > Users and Security > Front Desk Devices, Devices tab](../screenshots/howto-front-desk-devices.png)

## Before you start

- The computer has an OpenPMS API address ([set up the OpenPMS API](set-up-the-openpms-api.md)) and the server offers the front desk
  part. Without an address the two menu items below are not shown; with one they are, and a window the server cannot serve says why.
- Front Desk Devices needs the **Security Admin** permission: without it, a click says so. Getting your own PIN needs no permission.

## Enroll a tablet

1. Open **Setup** > **Users and Security** > **Front Desk Devices**, tab **Devices**, and click **New device**.
2. Optionally type the new device's name, choose its roles (**Staff sign-in**, **Patient check-in**) and, with clinics, its clinic.
3. Click **Get a code**. The code is shown once, large, with when it expires (10 minutes by default). Type it on the tablet; it works once.

The Devices tab lists every device with its clinic, roles, state and when it was last seen. **Edit** renames it or changes its roles or
clinic; **Unlock** lifts a lock after too many wrong PINs; **Revoke** stops a device at once (it must be enrolled again). **Show revoked**
lists the revoked ones too.

## Give staff their PINs

- **Your own PIN:** **File** > **Get a new PIN for the shared devices**, then **Get a new PIN**. The API makes the PIN; nobody chooses it.
  It is shown once: memorise it. Your old PIN stops working at once and your sessions on the shared devices end. Use it again whenever
  you forget your PIN.
- **Someone else's PIN** (Security Admin): tab **PINs**, **New PIN for a user...**, pick the user, then **Get a new PIN**. Give it to them in
  person; it is not shown again.
- **Disable** on the PINs tab stops a PIN and ends that person's device sessions. The tab never shows a PIN: Open PMS does not have them.

![A new PIN, shown once](../screenshots/howto-front-desk-pin.png)

## Settings and sessions

- Tab **Settings**: how long a staff, self check-in or chairside session may sit idle, after how many unused days a device is revoked,
  how old a health history may be before a patient is asked to review it, and the user the devices act as. Select one, **Edit**, then
  **Save**. New values apply to sessions opened afterwards. The values the API fixes (the lockout rules, the PIN limits) are not listed; a
  setting a newer server has and this version does not know is shown, and left as it is.
- Tab **Open sessions**: who is signed in on which device, and until when.

Reference: [the program's API mode](../specs/openpms-api-mode.md), section 3.8.
