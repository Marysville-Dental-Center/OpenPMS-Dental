# Documentation

Every document of Open PMS - Dental, by who reads it. Start with the [how-to guides](how-to/README.md).

| Folder | For | What is there |
|---|---|---|
| [how-to/](how-to/README.md) | Office staff and the administrator | Short task guides with screenshots |
| [admin/](#admin-running-an-office) | The office's administrator | Installing, the database server, moving from Open Dental, capture setup |
| [develop/](#develop-building-and-releasing) | Contributors | Building, testing, releasing, the repository |
| [specs/](#specs-designs-and-plans) | Contributors | What each feature does and why, and the plans of the big moves |
| [decisions/](#decisions-the-owners-answers) | Everyone | The owner's decisions, with dates and the owner's words |
| [reports/](reports/README.md) | Everyone | Audits, validation runs and dated reviews, as they were |
| [release-notes/](release-notes/) | Everyone | What each release changed |
| [port-notes/](port-notes/) | Contributors | One note per package: what changed, the tests, the review |
| [screenshots/](screenshots/README.md) | Contributors | The pictures in these documents and how they are made |

Also here: the [roadmap](roadmap.md) and [how Open PMS - Dental differs from Open Dental](differences.md).

## admin: running an office

| Document | What it covers |
|---|---|
| [installing.md](admin/installing.md) | The database server, the workstations and updates |
| [db-connection-security.md](admin/db-connection-security.md) | The server side of encrypted database connections and the program's database account |
| [adoption-runbook.md](admin/adoption-runbook.md) | Moving an office from Open Dental, step by step, with checks and rollback |
| [intraoral-capture-setup.md](admin/intraoral-capture-setup.md) | Setting up intraoral X-ray capture in a clinic, and what its notices mean |
| [launch-checks-3b.md](admin/launch-checks-3b.md) | The owner's checklist for the 64-bit .NET 10 build |

## develop: building and releasing

| Document | What it covers |
|---|---|
| [building.md](develop/building.md) | Prerequisites, the build, the solution layout, a development copy |
| [testing.md](develop/testing.md) | What the tests cover and how to run them |
| [manual-checks-modules-side-by-side.md](develop/manual-checks-modules-side-by-side.md) | Checks by hand for modules side by side (FB-2c): windows on two monitors, the right side |
| [release-process.md](develop/release-process.md) | Versions, the release build, the setup, the version guard |
| [repository-layout.md](develop/repository-layout.md) | What each folder holds, the branches |
| [third-party-source-builds.md](develop/third-party-source-builds.md) | The libraries built here from their source |

## specs: designs and plans

| Area | Documents |
|---|---|
| Features of this program | [CRM: leads, calls and texts](specs/crm.md) (its texts: [port note CRM-2](port-notes/CRM-2.md); who is calling: [port note CRM-3b](port-notes/CRM-3b.md); the strips at the top and the count after every action: [port note CRM-1c](port-notes/CRM-1c.md)), [click to call everywhere](specs/click-to-call.md), [scribing](specs/scribing.md), [inventory tracking](specs/inventory-tracking.md), [routine maintenance](specs/routine-maintenance.md) (round 2, step pictures, Yes/No results, corrective actions and work-day due dates: [MAINT-2](specs/routine-maintenance-2.md), built: [port note MAINT-2](port-notes/MAINT-2.md); moved onto the OpenPMS API: [MAINT-API](specs/maintenance-api.md), built on the program's side: [port note MAINT-API-1](port-notes/MAINT-API-1.md), on every computer with its release, no switch: [port note MAINT-API-2](port-notes/MAINT-API-2.md)), [visuals in their own windows](specs/visuals-in-own-windows.md), [where UI elements go](specs/ui-organization.md) (built: [port note UI-ORG-1](port-notes/UI-ORG-1.md)), [chart notes edited in the Chart module and claim payments typed into Edit Claim (FB-2a)](specs/fb2-chart-notes-and-claims.md), [blockouts moved on the schedule, images out of and into mounts (FB-2b)](specs/fb2-blockouts-and-mounts.md) (built: [port note FB-2b-1](port-notes/FB-2b-1.md), [port note FB-2b-2](port-notes/FB-2b-2.md)), [modules side by side (FB-2c)](specs/fb2-modules-side-by-side.md) (built: [port note FB-2c-1](port-notes/FB-2c-1.md), [port note FB-2c-2](port-notes/FB-2c-2.md), [port note FB-2c-5](port-notes/FB-2c-5.md)), [windows beside the program (FB-2d)](specs/fb2d-windows-beside-the-program.md) (built: [port note FB-2d-1](port-notes/FB-2d-1.md), [port note FB-2d-2](port-notes/FB-2d-2.md), [port note FB-2d-3](port-notes/FB-2d-3.md)), [the FB-2 mocks for staff review](specs/fb2-mocks/README.md), [FB-3: group notes, the tooth chart resizable, Family, deleting from Tx Plan, visits on procedure buttons, submenu marks](specs/fb3-revisions.md) ([its mocks](specs/fb3-mocks/README.md); built: [port note FB-3](port-notes/FB-3.md)), [a code's default notes into the visit's group note (FB-3g)](specs/fb3g-default-notes.md) (built: [port note FB-3g](port-notes/FB-3g.md)), [remembered SSH host keys](specs/ssh-host-keys.md), [database connection security](specs/db-connection-security.md), [tamper detection removed](specs/remove-tamper-detection.md), [the security log's hash removed](specs/remove-security-log-hash.md), [each patient a different e-mail address (UNIQUE-EMAIL)](specs/unique-patient-email.md) (built: [port note UNIQUE-EMAIL](port-notes/UNIQUE-EMAIL.md)), [permissions for the OpenPMS API's features](specs/openpms-api-permissions.md), [the BCBS Georgia dial-up removed](specs/remove-bcbs-georgia-dialup.md), [Open Dental HQ permissions reserved](specs/reserved-hq-permissions.md), [eligibility (271) import: frequency limits in years or months (ELIG-HSD)](specs/eligibility-frequency-import.md), [predeterminations decided by the provider (PREDET)](specs/predetermination-decision.md) (built: [port note PREDET-2](port-notes/PREDET-2.md), [port note PREDET-3](port-notes/PREDET-3.md), [port note PREDET-4](port-notes/PREDET-4.md)), [the office CA from Group Policy (CA-GPO)](specs/office-ca-from-group-policy.md), [claims, reports and eligibility through the OpenPMS API (CH-API)](specs/clearinghouse-openpms-api.md) ([port note CH-API](port-notes/CH-API.md)), [held claims, each sent by a person (HELD-CLAIMS)](specs/held-claims.md) ([port note HELD-CLAIMS](port-notes/HELD-CLAIMS.md); Send by Fax: [port note HELD-FAX](port-notes/HELD-FAX.md)), [the clearinghouse follow-ups: mailings, payers, interventions, events, the 5010 270, attachments, retry](specs/clearinghouse-followups.md) (design; the claims to mail: [port note CH-MAIL](port-notes/CH-MAIL.md); the payers' settings and payers the practice adds: [port note CH-PAYERS](port-notes/CH-PAYERS.md); a payer's site that needs a person: [port note CH-INTERVENE](port-notes/CH-INTERVENE.md); the API's event stream: [port note API-EVENTS](port-notes/API-EVENTS.md); built: [port note CH-270](port-notes/CH-270.md), [port note CH-ATTACH](port-notes/CH-ATTACH.md)), [the payer's claim number saved on the claim from 277s and ERAs (CH-PAYERNUM)](specs/payer-claim-number.md) ([port note CH-PAYERNUM](port-notes/CH-PAYERNUM.md)), [a patient found by a claim number in Select Patient (CH-CLAIMSEARCH)](specs/find-patient-by-claim-number.md) ([port note CH-CLAIMSEARCH](port-notes/CH-CLAIMSEARCH.md)), [declined treatment plan options (TP-DECLINE)](specs/declined-treatment-plans.md) ([port note TP-DECLINE](port-notes/TP-DECLINE.md)), [a claim's Initial or Replacement kept on its procedures (CLAIM-PROSTH)](specs/claim-prosthesis-choice.md) ([port note CLAIM-PROSTH](port-notes/CLAIM-PROSTH.md)), [the consistency audit's fixes: a claim's delivery state, payer values from the carrier, the insurance check's time, one alert list, one payer list](specs/consistency-fixes.md) (design; a claim's delivery in Edit Claim and the outstanding claims: [port note CH-DELIVERY](port-notes/CH-DELIVERY.md); one payer list: [port note PAYERS-ONE](port-notes/PAYERS-ONE.md)) |
| Imaging | [capture design](specs/imaging-capture-design.md), [camera photos go to one category](specs/imaging-camera-photo-category.md), [extra X-rays in a layout go to the unmounted bar](specs/imaging-extra-xrays-in-layout.md), [sensor driver settings per device](specs/sensor-settings-per-device.md), [capture metadata](specs/capture-metadata-v1.md), [the DICOM reader](specs/dicom-reader.md), [the sensor software's display image beside the 16-bit original (IMG-DISP)](specs/xray-display-rendering.md), [Capture settings without hex numbers: the driver names its capabilities (IMG-CAPLABEL)](specs/capture-capability-labels.md) |
| Open Dental's features, re-implemented | [24.4](specs/features-24.4.md), [25.1](specs/features-25.1.md), [25.2](specs/features-25.2.md), [25.3](specs/features-25.3.md), [25.4](specs/features-25.4.md), [26.1](specs/features-26.1.md), [26.2](specs/features-26.2.md), [port backlog](specs/port-backlog.md), schema changes [24.3 to 26.1](specs/schema-changes-24.3-to-26.1.md) and [26.1 to 26.2](specs/schema-changes-26.1-to-26.2.md), [vendor-direct integrations](specs/vendor-direct/README.md) |
| Big moves | [decoupling from Open Dental](specs/decoupling-plan.md), [.NET 10](specs/net10-plan.md), [the database code on any system](specs/cross-platform-database.md), [every text file UTF-8](specs/utf8-everywhere.md) ([port note UTF8-1](port-notes/UTF8-1.md)), [the program's own settings table](specs/fork-settings-table.md), [the program's API mode](specs/openpms-api-mode.md) (its practice settings in detail: [API-SET](specs/api-practice-settings.md); [port note API-SET-1](port-notes/API-SET-1.md), [port note API-SET-2](port-notes/API-SET-2.md), [port note API-SET-3](port-notes/API-SET-3.md)), [scheduling releases](specs/scheduling-releases.md) ([port note SREL-1](port-notes/SREL-1.md), [port note SREL-2](port-notes/SREL-2.md), [port note SREL-3](port-notes/SREL-3.md)), [native 64-bit survey](specs/native64-survey.md), [UI refresh](specs/ui-refresh-plan.md) (every shown control inside its container: [UI-EDGE](specs/ui-edge-rule.md), [port note UI-EDGE](port-notes/UI-EDGE.md); every shown window in the look: [DASH-THEME](specs/dash-theme.md), [port note DASH-THEME](port-notes/DASH-THEME.md)), [WPF tooth chart](specs/wpf-tooth-chart-plan.md), [EHR rebuild](specs/ehr-rebuild-plan.md), [EHR 2027 measures](specs/ehr-2027-measures-plan.md) |

## decisions: the owner's answers

| Document | What it covers |
|---|---|
| [owner-questions.md](decisions/owner-questions.md) | Every owner decision of the project, with the date and the owner's words |
| [imaging-capture-owner-questions.md](decisions/imaging-capture-owner-questions.md) | The owner's decisions on native intraoral capture |
