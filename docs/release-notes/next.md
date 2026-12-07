# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.3.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.3.1 are [v0.3.1.md](v0.3.1.md).

## So far

- **Patient Services Setup.** A new permission of Open PMS's own, in place of eServices Setup, for setting up what patients do on their own
  (online booking, the forms they owe, the patient app) through the OpenPMS API. It sits under Setup in Security, and the upgrade gives it
  to every user group that has Setup (fork migration step 2026120701). ([Design](../specs/api-practice-settings.md#6-permission-patient-services-setup).)
- **Claims, reports and eligibility through the OpenPMS API.** A clearinghouse can now be the practice's OpenPMS API: choose **OpenPMS API**
  as its connection in the clearinghouse setup, with no login or password. Send Claims, Get Reports and eligibility from the insurance plan
  then go through the API, with the screens staff know; a slow payer's eligibility answer can be waited for or picked up later with Get
  Reports. Batch insurance verification is the API's own while it is the eligibility clearinghouse.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md), [design](../specs/clearinghouse-openpms-api.md).)
- **Held claims.** A claim the OpenPMS API would enter on a payer's website waits until staff send it: **Held Claims** in Manage > Send
  Claims lists them, with **Send**, **Send by Mail** and **Send by Fax** (for a payer that takes claims by fax, once the OpenPMS API
  sends faxes), and the claims that failed with their reason. Each payer's **Send Claims
  Automatically** (Setup > Family/Insurance > Clearinghouses > Payers) lets its claims go on their own once the practice trusts it.
  ([How-to](../how-to/send-claims-through-the-openpms-api.md#held-claims), [design](../specs/held-claims.md).)
