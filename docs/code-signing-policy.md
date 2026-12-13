# Code signing policy

**Releases of Open PMS - Dental are not code-signed yet.** Windows shows the setup as coming from an unknown publisher: SmartScreen may
warn about it, and Smart App Control, where it is on, may block the setup or the program. Signing is planned
([design](specs/code-signing.md)); until releases are signed, this page says so.

What a download can be checked with today:

## The SHA-256 of the files

Each release page carries `SHA256SUMS.txt`: the SHA-256 of the setup (first line), of the source archive (second line) and of every file
the setup installs (`staging/...`). In PowerShell:

```powershell
Get-FileHash .\OpenPmsDental-<version>-Setup.exe -Algorithm SHA256
```

The hash must equal the setup's line. This shows the file is the one published on the release page. It does not show who built it: the
setup and `SHA256SUMS.txt` come from the same page.

## The build attestation

A build attestation is GitHub's signed record that a file was built by a named workflow of this repository, from a named tag, on GitHub's
own runners. The release build makes one for the setup, the source archive and `SHA256SUMS.txt` ([update-service.md](specs/update-service.md),
section 7); **0.4 is the first release that carries one** (releases 0.0 to 0.3.1 have none). For such a release, on any computer with the
[GitHub CLI](https://cli.github.com):

```text
gh attestation verify OpenPmsDental-<version>-Setup.exe --repo <owner>/OpenPMS-Dental --signer-workflow <owner>/OpenPMS-Dental/.github/workflows/release-build.yml --source-ref refs/tags/v<version> --deny-self-hosted-runners
```

`<owner>` is the repository's owner, as in the address of the release page. A pass ends with exit code 0 and "Verification succeeded!".
Anything else: do not install the file.

## How releases are built

- A release is the tag `v<version>` on `main`, built from that tag by the workflow `.github/workflows/release-build.yml` on GitHub's own
  Windows runner, with every tool and download pinned by version and SHA-256 and every NuGet package by its content hash. The workflow
  needs no secrets, and its runs and logs are public ([release-process.md](develop/release-process.md), "Building on GitHub Actions").
- Every release carries its source archive, `OpenPmsDental-<version>-source.zip`: the repository at the tag with the third-party source it
  builds.
- Nightly builds are test builds of `main`, published only as workflow artifacts, never as releases.

## Privacy

The program sends no information to other networked systems unless the user or the person installing or operating it asks for it: the
[privacy statement](privacy.md).

## Reporting a problem

A file that fails these checks, or anything else wrong with a release: open an issue in this repository. Never attach patient data.
