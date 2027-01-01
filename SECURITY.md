# Security policy

Open PMS - Dental runs a dental practice's records, so a security problem in it matters. Thank you for reporting one privately.

## Reporting a vulnerability

- Report it privately through GitHub: the repository's **Security** tab, **Report a vulnerability**. Only the maintainers see the report.
- If that button is not shown, open an issue that asks for a private contact and says nothing about the problem itself.
- Never put patient data in a report: no names, birth dates, phone numbers, notes or images. Use made-up data (555-01xx phone numbers,
  example.com addresses) to show the problem.
- Say which release or commit you found it in, what an attacker can do, and the steps to reproduce it.

We acknowledge a report within seven days, keep you told of progress, and credit you in the release notes unless you ask us not to. Please
give us a reasonable time to release a fix before you publish the details.

## Supported versions

Fixes go into the next release from `main`. An older release gets a fix only on a `release/<version>` branch made from its tag, when
practices still run it ([release process](docs/develop/release-process.md)). Use the newest release that is
[for your practice](README.md#is-it-for-your-practice).

## Scope

This repository: the program, its setup, its update mechanism and its database steps. The OpenPMS API, which runs on the practice's own
server, has [its own repository](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service) and policy. How the releases are checked: the [code signing policy](docs/code-signing-policy.md). What the
program sends and when: the [privacy statement](docs/privacy.md).
