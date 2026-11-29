# Port note: CRM-3a, the softphone core

Design: [specs/crm.md](../specs/crm.md), section 4.1. Status: the design is reviewed; the package is being built (this note is
completed with it).

## 1. What it adds

- PJSIP 2.18 (`pjsip/pjproject`, commit `bd4a7189d83d94237b6f42f3b8274664dbe6ff94`) declared in
  [third-party/native-dependencies.json](../../third-party/native-dependencies.json), fetched by `tools/Get-NativeDependencies.ps1` and
  built by `tools/Build-Softphone.ps1` outside the working tree.
- The program's own C shim, `native/softphone` (`opms_sip.c`, `opms_sip.h`, `config_site.h`, `CMakeLists.txt`), built into
  `opms_sip.dll` (x64).

## 2. The design review

One read-only review of section 4.1 before code. Its findings and what was done with them:

| Finding | Done |
|---|---|
| libsrtp links an OpenSSL it finds (GitHub's images have one) | `SRTP_WITH_OPENSSL=OFF`; the build checks the DLL imports only Windows' own DLLs and the Visual C++ runtime |
| libresample is LGPL 2.1, not BSD; pjlib-util has the GNU C library's getopt (LGPL) and public-domain hashes | the licences in the design and in `THIRD-PARTY-NOTICES.txt` |
| The design named one office's phone system and plans | the requirements on a phone system are generic (section 4.1.7) |
| PJSIP logs the address of a call it makes at level 4 | the shim forwards level 3 or lower and replaces the user part of every `sip:`, `sips:` and `tel:` address |
| TLS: wildcard certificates refused, IP addresses, self-signed phone systems | written down (section 4.1.4); the Test button shows the TLS reason |
| Shutdown without blocking; posts to a closed window | FormClosing awaits `StopAsync`; a failed post is logged and dropped |
| Continuations on the engine thread | `RunContinuationsAsynchronously`; the CRM-3b seams run on the thread pool |
| The null sound device | `pjsua_set_null_snd_dev`, no audio back end needed |
| RFC 5626 instance from a hash of the host name | SIP outbound off for the account |
| WMME device names in the ANSI code page | converted to UTF-8 in the shim |
