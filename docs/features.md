# What Open PMS does, with pictures

- **Scheduling:** the appointment book with operatories and providers, recall, the ASAP and unscheduled lists, confirmations.
- **Patients:** families and guarantors, demographics, medical history, sheets and patient forms.
- **Clinical:** a 3D tooth chart (rebuilt in WPF), the perio chart, procedures and progress notes, treatment plans, prescriptions.
- **Imaging:** the Imaging module with open-source TWAIN scanning, native sensor capture and an in-house DICOM reader.
- **Billing:** accounts, payments, payment plans, adjustments and statements.
- **Insurance:** plans and benefits, estimates, claims on paper, or electronically (X12) through your own account with a clearinghouse ([which ones](how-to/send-claims-through-your-own-clearinghouse.md#which-clearinghouses)), electronic remittances; frequency limits, with the payer's history where the server can ask for it.
- **Reports:** standard reports for any period, and dashboards.
- **Running the practice:** multiple clinics, users and permissions with an audit trail, task lists, email.
- **New in this fork:** inventory tracking and routine maintenance tracking; a CRM for leads and callers with calls and texts, a softphone with click to call; through the OpenPMS API, the practice's scheduled work, claims, workflow and alerts, and the shared front desk devices; updates from the practice's own update server.
- **Under the hood:** .NET 10, 64-bit and self-contained (the program carries its own runtime); MariaDB; everything through the practice's own OpenPMS API server ([how it runs](how-it-runs.md)).

What this program has that Open Dental doesn't, one by one: [How Open PMS - Dental differs from Open Dental](differences.md). What the server can't do yet: [its own list](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service/blob/main/docs/what-it-cant-do-yet.md)

## Screenshots

The program's own windows, with fictional patients and data only ([how they are made](screenshots/README.md)).

![The Appointments module: a day of appointments in three operatories, the module bar on the left and the main toolbar on top](screenshots/appointments.png)

| | |
|---|---|
| ![The Family module: a family of three with recall and a dental plan](screenshots/family.png) | ![The Account module: charges, portions and payments with their running balance, and the family's balances](screenshots/account.png) |
| ![The CRM module's Inbox with five made-up contacts that wait for a call, a text or a note, the overdue ones in red](screenshots/crm.png) | ![A CRM contact: a text to send, the contact's texts, calls and notes, and the contact's details](screenshots/howto-crm-text.png) |
| ![The 3D tooth chart with crowns, a filling, a sealant, a root canal, a tooth to be extracted, and lingual Class V restorations (L5) on an upper and a lower molar](screenshots/tooth-chart.png) | ![The Chart module: the 3D tooth chart with fillings in blue and planned work in red, the buttons that enter treatment, and the progress notes with a visit's group note](screenshots/chart.png) |
| ![The perio chart of a full exam: probing depths, gingival margin, bleeding, suppuration and furcations](screenshots/perio-chart.png) | ![The same tooth chart, tilted and turned with the right mouse button: the chewing surfaces show in the front rows](screenshots/tooth-chart-turned.png) |
| ![Intraoral camera capture: five photos taken into a template, with a synthetic camera picture](screenshots/camera-capture.png) | ![The Treatment Plan module: four planned procedures with insurance estimates and the patient's portion, and a predetermination that was sent](screenshots/treatment-plan.png) |
