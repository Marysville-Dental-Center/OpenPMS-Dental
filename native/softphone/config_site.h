/* PJSIP's build settings for the program's softphone (docs/specs/crm.md, section 4.1). tools/Build-Softphone.ps1 copies this file into
 * the fetched PJSIP tree as pjlib/include/pj/config_site.h before it builds PJSIP; its hash names the build folder, so a change here builds
 * PJSIP again. Everything else is the CMake options in tools/Build-Softphone.ps1.
 * Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root. */
#ifndef OPMS_PJSIP_CONFIG_SITE_H
#define OPMS_PJSIP_CONFIG_SITE_H

/* Audio only: no video code at all. */
#define PJMEDIA_HAS_VIDEO               0

/* One account for the phone system and a local one (direct calls in the tests); a few calls at once (a held call and a transfer). */
#define PJSUA_MAX_ACC                   4
#define PJSUA_MAX_CALLS                 4
#define PJSUA_MAX_PLAYERS               4
/* The softphone records nothing (recordings are the phone system's, owner 2026-11-29); pjsua needs a non-zero array size. */
#define PJSUA_MAX_RECORDERS             1

/* SRTP with the bundled libsrtp and its own crypto (no OpenSSL): SDES key exchange, AES-CM-128 with HMAC-SHA1. */
#define PJMEDIA_HAS_SRTP                1

/* No STUN, TURN, ICE or UPnP servers are configured by the shim (nothing phones home); the code stays in, unused. */

/* Log at most level 4 in the library itself: level 5 and 6 print whole SIP messages, and the shim never turns message logging on. */
#define PJ_LOG_MAX_LEVEL                4

#endif
