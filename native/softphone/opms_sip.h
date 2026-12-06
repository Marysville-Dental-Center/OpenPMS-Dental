/* opms_sip: the program's own flat C interface over PJSIP's pjsua, for the softphone (docs/specs/crm.md, section 4.1.2).
 * Plain arguments only (ints, UTF-8 strings, buffers the caller owns); no PJSIP type crosses this interface, so the C# layer declares no
 * PJSIP struct and an upgrade of PJSIP that changes one fails to compile this shim instead of crashing at run time.
 * Every function but opms_sip_api_version and opms_sip_status_text must be called on the one thread that called opms_sip_init.
 * Functions return PJSIP's status codes: 0 is success.
 * Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root. */
#ifndef OPMS_SIP_H
#define OPMS_SIP_H

#ifdef OPMS_SIP_EXPORTS
#define OPMS_SIP_API __declspec(dllexport)
#else
#define OPMS_SIP_API __declspec(dllimport)
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* The interface version; the C# layer refuses a DLL with another one. */
#define OPMS_SIP_API_VERSION 1

/* Transports. */
#define OPMS_SIP_TRANSPORT_UDP 0
#define OPMS_SIP_TRANSPORT_TCP 1
#define OPMS_SIP_TRANSPORT_TLS 2

/* SRTP use (opms_sip_account_add). */
#define OPMS_SIP_SRTP_OFF       0
#define OPMS_SIP_SRTP_OPTIONAL  1
#define OPMS_SIP_SRTP_MANDATORY 2

/* Event kinds (opms_sip_poll_event). */
#define OPMS_SIP_EV_REG_STATE         1 /* id: account; state: 1 registered, 0 not; code: SIP status; extra: 1 register, 0 unregister; text: reason */
#define OPMS_SIP_EV_INCOMING_CALL     2 /* id: call; extra: account; text: the caller's address (From) */
#define OPMS_SIP_EV_CALL_STATE        3 /* id: call; state: OPMS_SIP_CALL_*; code: last SIP status; extra: 0 we called, 1 we were called; text: reason */
#define OPMS_SIP_EV_CALL_MEDIA        4 /* id: call; state: OPMS_SIP_MEDIA_*; extra: 1 when the media is SRTP */
#define OPMS_SIP_EV_DTMF              5 /* id: call; code: the digit's character */
#define OPMS_SIP_EV_TRANSFER_STATUS   6 /* id: call; code: SIP status of the transfer target; state: 1 final */
#define OPMS_SIP_EV_TRANSFER_REQUEST  7 /* id: call; text: the address the other side transfers us to (accepted) */
#define OPMS_SIP_EV_LOG               8 /* state: level; text: PJSIP's log line */

/* Call states. */
#define OPMS_SIP_CALL_NULL         0
#define OPMS_SIP_CALL_CALLING      1
#define OPMS_SIP_CALL_INCOMING     2
#define OPMS_SIP_CALL_EARLY        3
#define OPMS_SIP_CALL_CONNECTING   4
#define OPMS_SIP_CALL_CONFIRMED    5
#define OPMS_SIP_CALL_DISCONNECTED 6

/* Media states. */
#define OPMS_SIP_MEDIA_NONE        0
#define OPMS_SIP_MEDIA_ACTIVE      1
#define OPMS_SIP_MEDIA_LOCAL_HOLD  2
#define OPMS_SIP_MEDIA_REMOTE_HOLD 3
#define OPMS_SIP_MEDIA_ERROR       4

/* The interface version (OPMS_SIP_API_VERSION). Any thread. */
OPMS_SIP_API int opms_sip_api_version(void);
/* PJSIP's version text, e.g. "2.18", into buffer. Any thread. */
OPMS_SIP_API int opms_sip_pjsip_version(char *buffer, int capacity);
/* The text of a status code into buffer. Any thread. */
OPMS_SIP_API int opms_sip_status_text(int status, char *buffer, int capacity);

/* Creates, initialises and starts pjsua on the calling thread, which becomes the only thread that may call this interface. log_level:
 * 0 to 4. null_audio: 1 uses no sound device (tests). */
OPMS_SIP_API int opms_sip_init(int log_level, int null_audio);
/* Ends every call, unregisters and destroys pjsua. */
OPMS_SIP_API int opms_sip_shutdown(void);
/* Polls PJSIP for up to msec milliseconds; returns the number of events handled, or a negative status. */
OPMS_SIP_API int opms_sip_handle_events(int msec);

/* A transport: kind OPMS_SIP_TRANSPORT_*, local port (0: any free one), bound to bind_address ("" or NULL: every address). For TLS,
 * verify_server 1 checks the server's certificate and name against the Windows certificate store. bound_port receives the port. */
OPMS_SIP_API int opms_sip_transport_create(int kind, int port, const char *bind_address, int verify_server, int *transport_id, int *bound_port);

/* An account on server:port over the transport created for kind. do_register 1 registers at once; 0 is an account without registration
 * (direct calls). srtp_mode OPMS_SIP_SRTP_*; secure_signaling 1 offers SRTP only over TLS. */
OPMS_SIP_API int opms_sip_account_add(const char *server, int port, int transport_id, int kind, const char *user, const char *password,
	int srtp_mode, int secure_signaling, int do_register, int *account_id);
/* Unregisters (when registered) and removes the account. */
OPMS_SIP_API int opms_sip_account_remove(int account_id);
/* Registers again (renew 1) or unregisters (renew 0). */
OPMS_SIP_API int opms_sip_account_set_registration(int account_id, int renew);

/* Calls uri (a sip: address) from the account. */
OPMS_SIP_API int opms_sip_call_make(int account_id, const char *uri, int *call_id);
/* Answers an incoming call with code (200 answers; 180 rings; 486 or 603 declines). */
OPMS_SIP_API int opms_sip_call_answer(int call_id, int code);
/* Ends the call (code 0: the usual one for its state). */
OPMS_SIP_API int opms_sip_call_hangup(int call_id, int code);
OPMS_SIP_API int opms_sip_call_hold(int call_id);
OPMS_SIP_API int opms_sip_call_unhold(int call_id);
/* Blind transfer (REFER) of the other side to uri. */
OPMS_SIP_API int opms_sip_call_transfer(int call_id, const char *uri);
/* Sends DTMF digits (0-9, *, #, A-D) as RFC 4733 events, or by SIP INFO when the call has no telephone events. */
OPMS_SIP_API int opms_sip_call_dtmf(int call_id, const char *digits);
/* 1 mutes the microphone into every call, 0 unmutes. */
OPMS_SIP_API int opms_sip_set_mute(int mute);
/* Ends every call. */
OPMS_SIP_API int opms_sip_hangup_all(void);

/* The number of audio devices (negative: a status). */
OPMS_SIP_API int opms_sip_audio_device_count(void);
/* Device index's name (UTF-8) and its input and output channel counts. */
OPMS_SIP_API int opms_sip_audio_device_info(int index, char *name, int capacity, int *input_count, int *output_count);
/* The devices used: indexes of opms_sip_audio_device_info, -1 the Windows default. */
OPMS_SIP_API int opms_sip_audio_set_devices(int capture_index, int playback_index);

/* The next event, or 0 when there is none (1 when one was returned). text is always terminated and cut to capacity. */
OPMS_SIP_API int opms_sip_poll_event(int *kind, int *id, int *state, int *code, int *extra, char *text, int capacity);

#ifdef __cplusplus
}
#endif

#endif
