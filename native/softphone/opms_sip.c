/* opms_sip: the program's own flat C interface over PJSIP's pjsua for the softphone (docs/specs/crm.md, section 4.1.2; opms_sip.h).
 * PJSIP runs without a worker thread (thread_cnt 0): the one thread that called opms_sip_init polls it (opms_sip_handle_events), so the
 * SIP callbacks below run on that thread; media callbacks (DTMF) come on PJSIP's media thread. Callbacks only queue events under a lock;
 * the C# layer drains the queue with opms_sip_poll_event. Text from the network is cut to the caller's buffer and always terminated.
 * Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root. */
#ifndef OPMS_SIP_EXPORTS
#define OPMS_SIP_EXPORTS
#endif
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <string.h>
#include <pjsua-lib/pjsua.h>
#include <pjmedia/transport_srtp.h>
#include <pjmedia/tonegen.h>
#include "opms_sip.h"

#define OPMS_TEXT_MAX      256
#define OPMS_QUEUE_SIZE    512
#define OPMS_URI_MAX       512
#define OPMS_FIELD_MAX     255
#define OPMS_PASSWORD_MAX  128

typedef struct opms_event {
	int kind;
	int id;
	int state;
	int code;
	int extra;
	char text[OPMS_TEXT_MAX];
} opms_event;

static INIT_ONCE g_init_once = INIT_ONCE_STATIC_INIT;
static CRITICAL_SECTION g_lock;
static opms_event g_queue[OPMS_QUEUE_SIZE];
static int g_queue_head;
static int g_queue_count;
static DWORD g_owner_thread;
static int g_started;
/* The address each SIP transport was bound to, "" when it was all of them: a call's audio (RTP) is bound to the same one. */
static char g_bind_address[PJSUA_MAX_TRANSPORTS][64];

/* The tones: the ring of an incoming call and the ringback of a call we placed, each a looping tone generator in the conference bridge. */
static pj_pool_t *g_pool;
static pjmedia_port *g_ring_port;
static pjmedia_port *g_ringback_port;
static pjsua_conf_port_id g_ring_slot = PJSUA_INVALID_ID;
static pjsua_conf_port_id g_ringback_slot = PJSUA_INVALID_ID;
static int g_ring_on[PJSUA_MAX_CALLS];
static int g_ringback_on[PJSUA_MAX_CALLS];
static int g_ring_count;
static int g_ringback_count;

static BOOL CALLBACK init_lock(PINIT_ONCE once, PVOID parameter, PVOID *context)
{
	(void)once; (void)parameter; (void)context;
	InitializeCriticalSection(&g_lock);
	return TRUE;
}

static void ensure_lock(void)
{
	InitOnceExecuteOnce(&g_init_once, init_lock, NULL, NULL);
}

/* Copies len bytes of source (or up to its terminator when len < 0) into target, cut to capacity, always terminated. */
static void copy_text(char *target, int capacity, const char *source, int len)
{
	int n;
	if (target == NULL || capacity <= 0) {
		return;
	}
	if (source == NULL) {
		target[0] = '\0';
		return;
	}
	n = len < 0 ? (int)strnlen(source, (size_t)capacity) : len;
	if (n > capacity - 1) {
		n = capacity - 1;
	}
	memcpy(target, source, (size_t)n);
	target[n] = '\0';
}

static void push_event(int kind, int id, int state, int code, int extra, const char *text, int len)
{
	int index;
	ensure_lock();
	EnterCriticalSection(&g_lock);
	if (g_queue_count < OPMS_QUEUE_SIZE) {
		index = (g_queue_head + g_queue_count) % OPMS_QUEUE_SIZE;
		g_queue[index].kind = kind;
		g_queue[index].id = id;
		g_queue[index].state = state;
		g_queue[index].code = code;
		g_queue[index].extra = extra;
		copy_text(g_queue[index].text, OPMS_TEXT_MAX, text, len);
		g_queue_count++;
	}
	/* A full queue drops the event: the C# layer polls every 10 ms, so only a flood of log lines fills it. */
	LeaveCriticalSection(&g_lock);
}

static void push_event_str(int kind, int id, int state, int code, int extra, const pj_str_t *text)
{
	if (text == NULL || text->ptr == NULL) {
		push_event(kind, id, state, code, extra, "", 0);
	}
	else {
		push_event(kind, id, state, code, extra, text->ptr, (int)text->slen);
	}
}

static int is_owner_thread(void)
{
	return g_started && GetCurrentThreadId() == g_owner_thread;
}

/* A value that goes into a SIP address or header: 1 to max_len bytes, no control character, space, quote, angle bracket or backslash
 * (so nothing can end a header or an address early). */
static int is_token(const char *s, int max_len)
{
	size_t n;
	size_t i;
	if (s == NULL) {
		return 0;
	}
	n = strnlen(s, (size_t)max_len + 1);
	if (n == 0 || n > (size_t)max_len) {
		return 0;
	}
	for (i = 0; i < n; i++) {
		unsigned char c = (unsigned char)s[i];
		if (c <= 0x20 || c == 0x7f || c == '"' || c == '<' || c == '>' || c == '\\') {
			return 0;
		}
	}
	return 1;
}

/* A password: up to max_len bytes, no control character. */
static int is_password(const char *s, int max_len)
{
	size_t n;
	size_t i;
	if (s == NULL) {
		return 0;
	}
	n = strnlen(s, (size_t)max_len + 1);
	if (n > (size_t)max_len) {
		return 0;
	}
	for (i = 0; i < n; i++) {
		unsigned char c = (unsigned char)s[i];
		if (c < 0x20 || c == 0x7f) {
			return 0;
		}
	}
	return 1;
}

static int map_call_state(pjsip_inv_state state)
{
	switch (state) {
	case PJSIP_INV_STATE_CALLING: return OPMS_SIP_CALL_CALLING;
	case PJSIP_INV_STATE_INCOMING: return OPMS_SIP_CALL_INCOMING;
	case PJSIP_INV_STATE_EARLY: return OPMS_SIP_CALL_EARLY;
	case PJSIP_INV_STATE_CONNECTING: return OPMS_SIP_CALL_CONNECTING;
	case PJSIP_INV_STATE_CONFIRMED: return OPMS_SIP_CALL_CONFIRMED;
	case PJSIP_INV_STATE_DISCONNECTED: return OPMS_SIP_CALL_DISCONNECTED;
	default: return OPMS_SIP_CALL_NULL;
	}
}

static int map_media_state(pjsua_call_media_status status)
{
	switch (status) {
	case PJSUA_CALL_MEDIA_ACTIVE: return OPMS_SIP_MEDIA_ACTIVE;
	case PJSUA_CALL_MEDIA_LOCAL_HOLD: return OPMS_SIP_MEDIA_LOCAL_HOLD;
	case PJSUA_CALL_MEDIA_REMOTE_HOLD: return OPMS_SIP_MEDIA_REMOTE_HOLD;
	case PJSUA_CALL_MEDIA_ERROR: return OPMS_SIP_MEDIA_ERROR;
	default: return OPMS_SIP_MEDIA_NONE;
	}
}

#pragma region Tones
static pj_status_t create_tone(const char *name, unsigned on_msec, unsigned off_msec, pjmedia_port **port, pjsua_conf_port_id *slot)
{
	pj_status_t status;
	pj_str_t port_name;
	pjmedia_tone_desc tone[1];
	port_name = pj_str((char *)name);
	status = pjmedia_tonegen_create2(g_pool, &port_name, 8000, 1, 160, 16, PJMEDIA_TONEGEN_LOOP, port);
	if (status != PJ_SUCCESS) {
		return status;
	}
	pj_bzero(tone, sizeof(tone));
	tone[0].freq1 = 440;
	tone[0].freq2 = 480;
	tone[0].on_msec = (short)on_msec;
	tone[0].off_msec = (short)off_msec;
	status = pjmedia_tonegen_play(*port, 1, tone, PJMEDIA_TONEGEN_LOOP);
	if (status != PJ_SUCCESS) {
		return status;
	}
	return pjsua_conf_add_port(g_pool, *port, slot);
}

static void destroy_tones(void)
{
	if (g_ring_slot != PJSUA_INVALID_ID) {
		pjsua_conf_remove_port(g_ring_slot);
		g_ring_slot = PJSUA_INVALID_ID;
	}
	if (g_ringback_slot != PJSUA_INVALID_ID) {
		pjsua_conf_remove_port(g_ringback_slot);
		g_ringback_slot = PJSUA_INVALID_ID;
	}
	if (g_ring_port != NULL) {
		pjmedia_port_destroy(g_ring_port);
		g_ring_port = NULL;
	}
	if (g_ringback_port != NULL) {
		pjmedia_port_destroy(g_ringback_port);
		g_ringback_port = NULL;
	}
	if (g_pool != NULL) {
		pj_pool_release(g_pool);
		g_pool = NULL;
	}
	pj_bzero(g_ring_on, sizeof(g_ring_on));
	pj_bzero(g_ringback_on, sizeof(g_ringback_on));
	g_ring_count = 0;
	g_ringback_count = 0;
}

static void tone_start(int *on, int *count, pjmedia_port *port, pjsua_conf_port_id slot, pjsua_call_id call_id)
{
	if (call_id < 0 || call_id >= PJSUA_MAX_CALLS || slot == PJSUA_INVALID_ID || on[call_id]) {
		return;
	}
	on[call_id] = 1;
	if (++(*count) == 1) {
		pjmedia_tonegen_rewind(port);
		pjsua_conf_connect(slot, 0);
	}
}

static void tone_stop(int *on, int *count, pjsua_conf_port_id slot, pjsua_call_id call_id)
{
	if (call_id < 0 || call_id >= PJSUA_MAX_CALLS || slot == PJSUA_INVALID_ID || !on[call_id]) {
		return;
	}
	on[call_id] = 0;
	if (--(*count) == 0) {
		pjsua_conf_disconnect(slot, 0);
	}
}

static void tones_stop(pjsua_call_id call_id)
{
	tone_stop(g_ring_on, &g_ring_count, g_ring_slot, call_id);
	tone_stop(g_ringback_on, &g_ringback_count, g_ringback_slot, call_id);
}
#pragma endregion

#pragma region Callbacks
/* Replaces the user part of every sip:, sips: and tel: address in text (terminated, at most capacity) with ***, so no dialled or calling
 * number reaches the program's log: "sip:5550123@host" becomes "sip:***@host", "tel:+15550123" becomes "tel:***". */
static void scrub_addresses(char *text, int capacity)
{
	char result[OPMS_TEXT_MAX];
	int in = 0;
	int out = 0;
	int length = (int)strnlen(text, (size_t)capacity);
	while (in < length && out < OPMS_TEXT_MAX - 4) {
		int scheme = 0;
		if (_strnicmp(text + in, "sips:", 5) == 0) {
			scheme = 5;
		}
		else if (_strnicmp(text + in, "sip:", 4) == 0 || _strnicmp(text + in, "tel:", 4) == 0) {
			scheme = 4;
		}
		if (scheme > 0 && out + scheme + 3 < OPMS_TEXT_MAX) {
			int is_tel = _strnicmp(text + in, "tel:", 4) == 0;
			int end = in + scheme;
			int at = -1;
			memcpy(result + out, text + in, (size_t)scheme);
			out += scheme;
			/* The address runs to a character that cannot be in it. */
			while (end < length && text[end] != '>' && text[end] != ' ' && text[end] != '"' && text[end] != '\r' && text[end] != '\n'
				&& text[end] != ';' && text[end] != ',')
			{
				if (text[end] == '@' && at < 0) {
					at = end;
				}
				end++;
			}
			memcpy(result + out, "***", 3);
			out += 3;
			/* sip:host alone (no user part) keeps nothing either: a host is not a number, but the rule stays simple. */
			in = is_tel || at < 0 ? end : at;
			continue;
		}
		result[out++] = text[in++];
	}
	result[out] = '\0';
	copy_text(text, capacity, result, -1);
}

static void on_log(int level, const char *data, int len)
{
	char line[OPMS_TEXT_MAX];
	/* Level 3 or lower only: PJSIP logs the address of a call it makes at level 4. Message logging stays off, so no SIP message (and no
	 * Authorization header) reaches this. PJSIP's lines end with a line break; the C# layer trims. */
	if (level > 3) {
		return;
	}
	copy_text(line, sizeof(line), data, len);
	scrub_addresses(line, sizeof(line));
	push_event(OPMS_SIP_EV_LOG, 0, level, 0, 0, line, -1);
}

static void on_reg_state2(pjsua_acc_id acc_id, pjsua_reg_info *info)
{
	pjsua_acc_info acc_info;
	int registered = 0;
	int renew = info != NULL && info->renew ? 1 : 0;
	if (pjsua_acc_get_info(acc_id, &acc_info) != PJ_SUCCESS) {
		push_event(OPMS_SIP_EV_REG_STATE, acc_id, 0, 0, renew, "", 0);
		return;
	}
	registered = renew && acc_info.status / 100 == 2 && acc_info.expires > 0 ? 1 : 0;
	push_event_str(OPMS_SIP_EV_REG_STATE, acc_id, registered, (int)acc_info.status, renew, &acc_info.status_text);
}

static void on_incoming_call(pjsua_acc_id acc_id, pjsua_call_id call_id, pjsip_rx_data *rdata)
{
	pjsua_call_info call_info;
	(void)rdata;
	if (pjsua_call_get_info(call_id, &call_info) != PJ_SUCCESS) {
		return;
	}
	push_event_str(OPMS_SIP_EV_INCOMING_CALL, call_id, 0, 0, acc_id, &call_info.remote_info);
	pjsua_call_answer(call_id, 180, NULL, NULL);
	tone_start(g_ring_on, &g_ring_count, g_ring_port, g_ring_slot, call_id);
}

static void on_call_state(pjsua_call_id call_id, pjsip_event *e)
{
	pjsua_call_info call_info;
	int state;
	(void)e;
	if (pjsua_call_get_info(call_id, &call_info) != PJ_SUCCESS) {
		return;
	}
	state = map_call_state(call_info.state);
	push_event_str(OPMS_SIP_EV_CALL_STATE, call_id, state, (int)call_info.last_status, call_info.role == PJSIP_ROLE_UAS ? 1 : 0,
		&call_info.last_status_text);
	if (state == OPMS_SIP_CALL_EARLY && call_info.role == PJSIP_ROLE_UAC && call_info.last_status == PJSIP_SC_RINGING
		&& call_info.media_status != PJSUA_CALL_MEDIA_ACTIVE)
	{
		tone_start(g_ringback_on, &g_ringback_count, g_ringback_port, g_ringback_slot, call_id);
	}
	else if (state == OPMS_SIP_CALL_CONNECTING || state == OPMS_SIP_CALL_CONFIRMED || state == OPMS_SIP_CALL_DISCONNECTED) {
		tones_stop(call_id);
	}
}

static void on_call_media_state(pjsua_call_id call_id)
{
	pjsua_call_info call_info;
	pjmedia_transport_info transport_info;
	pjmedia_srtp_info *srtp_info;
	unsigned i;
	int secure = 0;
	if (pjsua_call_get_info(call_id, &call_info) != PJ_SUCCESS) {
		return;
	}
	if (call_info.media_status == PJSUA_CALL_MEDIA_ACTIVE || call_info.media_status == PJSUA_CALL_MEDIA_REMOTE_HOLD) {
		/* Early media (a 183 with a voice announcement) replaces the ringback tone. */
		tone_stop(g_ringback_on, &g_ringback_count, g_ringback_slot, call_id);
		if (call_info.conf_slot != PJSUA_INVALID_ID) {
			pjsua_conf_connect(call_info.conf_slot, 0);
			pjsua_conf_connect(0, call_info.conf_slot);
		}
	}
	else if (call_info.conf_slot != PJSUA_INVALID_ID) {
		pjsua_conf_disconnect(call_info.conf_slot, 0);
		pjsua_conf_disconnect(0, call_info.conf_slot);
	}
	for (i = 0; i < call_info.media_cnt; i++) {
		if (call_info.media[i].type != PJMEDIA_TYPE_AUDIO) {
			continue;
		}
		pjmedia_transport_info_init(&transport_info);
		if (pjsua_call_get_med_transport_info(call_id, call_info.media[i].index, &transport_info) == PJ_SUCCESS) {
			srtp_info = (pjmedia_srtp_info *)pjmedia_transport_info_get_spc_info(&transport_info, PJMEDIA_TRANSPORT_TYPE_SRTP);
			if (srtp_info != NULL && srtp_info->active) {
				secure = 1;
			}
		}
		break;
	}
	push_event(OPMS_SIP_EV_CALL_MEDIA, call_id, map_media_state(call_info.media_status), 0, secure, "", 0);
}

static void on_dtmf_digit2(pjsua_call_id call_id, const pjsua_dtmf_info *info)
{
	if (info == NULL) {
		return;
	}
	push_event(OPMS_SIP_EV_DTMF, call_id, 0, (int)info->digit, (int)info->method, "", 0);
}

static void on_call_transfer_status(pjsua_call_id call_id, int st_code, const pj_str_t *st_text, pj_bool_t final, pj_bool_t *p_cont)
{
	push_event_str(OPMS_SIP_EV_TRANSFER_STATUS, call_id, final ? 1 : 0, st_code, 0, st_text);
	if (p_cont != NULL) {
		*p_cont = PJ_TRUE;
	}
}

static void on_call_transfer_request2(pjsua_call_id call_id, const pj_str_t *dst, pjsip_status_code *code, pjsua_call_setting *opt)
{
	(void)code; (void)opt;
	/* Accepted (202), as pjsua does by default: the other side asked us to call dst. */
	push_event_str(OPMS_SIP_EV_TRANSFER_REQUEST, call_id, 0, 0, 0, dst);
}
#pragma endregion

#pragma region Interface
OPMS_SIP_API int opms_sip_api_version(void)
{
	return OPMS_SIP_API_VERSION;
}

OPMS_SIP_API int opms_sip_pjsip_version(char *buffer, int capacity)
{
	copy_text(buffer, capacity, pj_get_version(), -1);
	return PJ_SUCCESS;
}

OPMS_SIP_API int opms_sip_status_text(int status, char *buffer, int capacity)
{
	pj_str_t text;
	if (buffer == NULL || capacity <= 0) {
		return PJ_EINVAL;
	}
	text = pj_strerror((pj_status_t)status, buffer, (pj_size_t)capacity);
	buffer[text.slen < capacity ? text.slen : capacity - 1] = '\0';
	return PJ_SUCCESS;
}

OPMS_SIP_API int opms_sip_init(int log_level, int null_audio)
{
	pj_status_t status;
	pjsua_config ua_config;
	pjsua_logging_config log_config;
	pjsua_media_config media_config;
	pj_str_t codec;
	ensure_lock();
	if (g_started) {
		return PJ_EEXISTS;
	}
	if (log_level < 0 || log_level > 4) {
		return PJ_EINVAL;
	}
	EnterCriticalSection(&g_lock);
	g_queue_head = 0;
	g_queue_count = 0;
	LeaveCriticalSection(&g_lock);
	/* Nothing on the console before pjsua_init sets the log callback (a program has no console; the tests' output stays clean). */
	pj_log_set_level(0);
	status = pjsua_create();
	if (status != PJ_SUCCESS) {
		return status;
	}
	pjsua_config_default(&ua_config);
	ua_config.thread_cnt = 0;
	ua_config.max_calls = PJSUA_MAX_CALLS;
	ua_config.user_agent = pj_str((char *)"OpenPMS-Dental");
	ua_config.nameserver_count = 0;
	ua_config.stun_srv_cnt = 0;
	ua_config.cb.on_reg_state2 = &on_reg_state2;
	ua_config.cb.on_incoming_call = &on_incoming_call;
	ua_config.cb.on_call_state = &on_call_state;
	ua_config.cb.on_call_media_state = &on_call_media_state;
	ua_config.cb.on_dtmf_digit2 = &on_dtmf_digit2;
	ua_config.cb.on_call_transfer_status = &on_call_transfer_status;
	ua_config.cb.on_call_transfer_request2 = &on_call_transfer_request2;
	pjsua_logging_config_default(&log_config);
	log_config.msg_logging = PJ_FALSE;
	log_config.level = (unsigned)log_level;
	log_config.console_level = (unsigned)log_level;
	log_config.cb = &on_log;
	pjsua_media_config_default(&media_config);
	media_config.no_vad = PJ_TRUE;
	status = pjsua_init(&ua_config, &log_config, &media_config);
	if (status != PJ_SUCCESS) {
		pjsua_destroy();
		return status;
	}
	status = pjsua_start();
	if (status != PJ_SUCCESS) {
		pjsua_destroy();
		return status;
	}
	codec = pj_str((char *)"G722/16000");
	pjsua_codec_set_priority(&codec, 200);
	codec = pj_str((char *)"PCMU/8000");
	pjsua_codec_set_priority(&codec, 190);
	codec = pj_str((char *)"PCMA/8000");
	pjsua_codec_set_priority(&codec, 180);
	if (null_audio) {
		status = pjsua_set_null_snd_dev();
		if (status != PJ_SUCCESS) {
			pjsua_destroy();
			return status;
		}
	}
	g_pool = pjsua_pool_create("opms_tones", 1024, 1024);
	if (g_pool == NULL) {
		pjsua_destroy();
		return PJ_ENOMEM;
	}
	/* The ring of an incoming call: 1 s on, 3 s off; the ringback of a call placed: 2 s on, 4 s off (440 + 480 Hz, North America). */
	status = create_tone("ring", 1000, 3000, &g_ring_port, &g_ring_slot);
	if (status == PJ_SUCCESS) {
		status = create_tone("ringback", 2000, 4000, &g_ringback_port, &g_ringback_slot);
	}
	if (status != PJ_SUCCESS) {
		destroy_tones();
		pjsua_destroy();
		return status;
	}
	g_owner_thread = GetCurrentThreadId();
	g_started = 1;
	return PJ_SUCCESS;
}

OPMS_SIP_API int opms_sip_shutdown(void)
{
	pj_status_t status;
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	pjsua_call_hangup_all();
	destroy_tones();
	/* pjsua_destroy unregisters every account and waits a short time for the answers. */
	status = pjsua_destroy();
	g_started = 0;
	g_owner_thread = 0;
	return status;
}

OPMS_SIP_API int opms_sip_handle_events(int msec)
{
	if (!is_owner_thread()) {
		return -PJ_EINVALIDOP;
	}
	if (msec < 0 || msec > 1000) {
		msec = 10;
	}
	return pjsua_handle_events((unsigned)msec);
}

OPMS_SIP_API int opms_sip_transport_create(int kind, int port, const char *bind_address, int verify_server, int *transport_id, int *bound_port)
{
	pj_status_t status;
	pjsua_transport_config config;
	pjsua_transport_info info;
	pjsua_transport_id id;
	pjsip_transport_type_e type;
	char address[64];
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (transport_id == NULL || port < 0 || port > 65535) {
		return PJ_EINVAL;
	}
	switch (kind) {
	case OPMS_SIP_TRANSPORT_UDP: type = PJSIP_TRANSPORT_UDP; break;
	case OPMS_SIP_TRANSPORT_TCP: type = PJSIP_TRANSPORT_TCP; break;
	case OPMS_SIP_TRANSPORT_TLS: type = PJSIP_TRANSPORT_TLS; break;
	default: return PJ_EINVAL;
	}
	pjsua_transport_config_default(&config);
	config.port = (unsigned)port;
	if (bind_address != NULL && bind_address[0] != '\0') {
		if (!is_token(bind_address, 63)) {
			return PJ_EINVAL;
		}
		copy_text(address, sizeof(address), bind_address, -1);
		config.bound_addr = pj_str(address);
	}
	if (type == PJSIP_TRANSPORT_TLS) {
		config.tls_setting.verify_server = verify_server ? PJ_TRUE : PJ_FALSE;
		config.tls_setting.proto = PJ_SSL_SOCK_PROTO_TLS1_2 | PJ_SSL_SOCK_PROTO_TLS1_3;
	}
	status = pjsua_transport_create(type, &config, &id);
	if (status != PJ_SUCCESS) {
		return status;
	}
	*transport_id = id;
	if (id >= 0 && id < PJSUA_MAX_TRANSPORTS) {
		copy_text(g_bind_address[id], sizeof(g_bind_address[id]), config.bound_addr.slen > 0 ? address : "", -1);
	}
	if (bound_port != NULL) {
		*bound_port = 0;
		if (pjsua_transport_get_info(id, &info) == PJ_SUCCESS) {
			*bound_port = info.local_name.port;
		}
	}
	return PJ_SUCCESS;
}

/* "host" or "[v6]" into target. */
static void format_host(char *target, size_t capacity, const char *server)
{
	if (strchr(server, ':') != NULL && server[0] != '[') {
		_snprintf_s(target, capacity, _TRUNCATE, "[%s]", server);
	}
	else {
		_snprintf_s(target, capacity, _TRUNCATE, "%s", server);
	}
}

OPMS_SIP_API int opms_sip_account_add(const char *server, int port, int transport_id, int kind, const char *user, const char *password,
	int srtp_mode, int secure_signaling, int do_register, int *account_id)
{
	pj_status_t status;
	pjsua_acc_config config;
	pjsua_acc_id id;
	char host[OPMS_FIELD_MAX + 3];
	char id_uri[OPMS_URI_MAX];
	char reg_uri[OPMS_URI_MAX];
	char user_copy[OPMS_FIELD_MAX + 1];
	char password_copy[OPMS_PASSWORD_MAX + 1];
	const char *transport_param;
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (account_id == NULL || !is_token(server, OPMS_FIELD_MAX) || !is_token(user, OPMS_FIELD_MAX) || port < 1 || port > 65535
		|| (password != NULL && !is_password(password, OPMS_PASSWORD_MAX)))
	{
		return PJ_EINVAL;
	}
	switch (kind) {
	case OPMS_SIP_TRANSPORT_UDP: transport_param = ""; break;
	case OPMS_SIP_TRANSPORT_TCP: transport_param = ";transport=tcp"; break;
	case OPMS_SIP_TRANSPORT_TLS: transport_param = ";transport=tls"; break;
	default: return PJ_EINVAL;
	}
	format_host(host, sizeof(host), server);
	_snprintf_s(id_uri, sizeof(id_uri), _TRUNCATE, "sip:%s@%s", user, host);
	_snprintf_s(reg_uri, sizeof(reg_uri), _TRUNCATE, "sip:%s:%d%s", host, port, transport_param);
	copy_text(user_copy, sizeof(user_copy), user, -1);
	copy_text(password_copy, sizeof(password_copy), password != NULL ? password : "", -1);
	pjsua_acc_config_default(&config);
	config.id = pj_str(id_uri);
	config.transport_id = transport_id;
	if (transport_id >= 0 && transport_id < PJSUA_MAX_TRANSPORTS && g_bind_address[transport_id][0] != '\0') {
		config.rtp_cfg.bound_addr = pj_str(g_bind_address[transport_id]);
	}
	config.register_on_acc_add = do_register ? PJ_TRUE : PJ_FALSE;
	if (do_register) {
		config.reg_uri = pj_str(reg_uri);
	}
	if (password != NULL && password[0] != '\0') {
		config.cred_count = 1;
		config.cred_info[0].realm = pj_str((char *)"*");
		config.cred_info[0].scheme = pj_str((char *)"digest");
		config.cred_info[0].username = pj_str(user_copy);
		config.cred_info[0].data_type = PJSIP_CRED_DATA_PLAIN_PASSWD;
		config.cred_info[0].data = pj_str(password_copy);
	}
	switch (srtp_mode) {
	case OPMS_SIP_SRTP_OPTIONAL: config.use_srtp = PJMEDIA_SRTP_OPTIONAL; break;
	case OPMS_SIP_SRTP_MANDATORY: config.use_srtp = PJMEDIA_SRTP_MANDATORY; break;
	default: config.use_srtp = PJMEDIA_SRTP_DISABLED; break;
	}
	config.srtp_secure_signaling = secure_signaling ? 1 : 0;
	/* No SIP outbound (RFC 5626): the account registers as an ordinary binding of this computer's contact, also when several computers
	 * register the same account. With it on,
	 * PJSIP sends a +sip.instance derived from a hash of the host name, and a phone system that supports it may replace one binding with
	 * another's. */
	config.use_rfc5626 = PJ_FALSE;
	/* pjsua_acc_add copies every string of the config into the account's own pool. */
	status = pjsua_acc_add(&config, PJ_FALSE, &id);
	SecureZeroMemory(password_copy, sizeof(password_copy));
	if (status != PJ_SUCCESS) {
		return status;
	}
	*account_id = id;
	return PJ_SUCCESS;
}

OPMS_SIP_API int opms_sip_account_remove(int account_id)
{
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (!pjsua_acc_is_valid(account_id)) {
		return PJ_EINVAL;
	}
	return pjsua_acc_del(account_id);
}

OPMS_SIP_API int opms_sip_account_set_registration(int account_id, int renew)
{
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (!pjsua_acc_is_valid(account_id)) {
		return PJ_EINVAL;
	}
	return pjsua_acc_set_registration(account_id, renew ? PJ_TRUE : PJ_FALSE);
}

OPMS_SIP_API int opms_sip_call_make(int account_id, const char *uri, int *call_id)
{
	pj_status_t status;
	pj_str_t destination;
	pjsua_call_id id;
	char uri_copy[OPMS_URI_MAX];
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (call_id == NULL || !is_token(uri, OPMS_URI_MAX - 1) || strncmp(uri, "sip:", 4) != 0) {
		return PJ_EINVAL;
	}
	copy_text(uri_copy, sizeof(uri_copy), uri, -1);
	destination = pj_str(uri_copy);
	status = pjsua_call_make_call(account_id, &destination, NULL, NULL, NULL, &id);
	if (status != PJ_SUCCESS) {
		return status;
	}
	*call_id = id;
	return PJ_SUCCESS;
}

OPMS_SIP_API int opms_sip_call_answer(int call_id, int code)
{
	pj_status_t status;
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (!pjsua_call_is_active(call_id) || code < 100 || code > 699) {
		return PJ_EINVAL;
	}
	status = pjsua_call_answer(call_id, (unsigned)code, NULL, NULL);
	if (code >= 200) {
		tones_stop(call_id);
	}
	return status;
}

OPMS_SIP_API int opms_sip_call_hangup(int call_id, int code)
{
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (!pjsua_call_is_active(call_id) || (code != 0 && (code < 300 || code > 699))) {
		return PJ_EINVAL;
	}
	tones_stop(call_id);
	return pjsua_call_hangup(call_id, (unsigned)code, NULL, NULL);
}

OPMS_SIP_API int opms_sip_call_hold(int call_id)
{
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (!pjsua_call_is_active(call_id)) {
		return PJ_EINVAL;
	}
	return pjsua_call_set_hold(call_id, NULL);
}

OPMS_SIP_API int opms_sip_call_unhold(int call_id)
{
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (!pjsua_call_is_active(call_id)) {
		return PJ_EINVAL;
	}
	return pjsua_call_reinvite(call_id, PJSUA_CALL_UNHOLD, NULL);
}

OPMS_SIP_API int opms_sip_call_transfer(int call_id, const char *uri)
{
	pj_str_t destination;
	char uri_copy[OPMS_URI_MAX];
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (!pjsua_call_is_active(call_id) || !is_token(uri, OPMS_URI_MAX - 1) || strncmp(uri, "sip:", 4) != 0) {
		return PJ_EINVAL;
	}
	copy_text(uri_copy, sizeof(uri_copy), uri, -1);
	destination = pj_str(uri_copy);
	return pjsua_call_xfer(call_id, &destination, NULL);
}

OPMS_SIP_API int opms_sip_call_dtmf(int call_id, const char *digits)
{
	pj_status_t status;
	pjsua_call_send_dtmf_param param;
	char copy[33];
	size_t n;
	size_t i;
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (!pjsua_call_is_active(call_id) || digits == NULL) {
		return PJ_EINVAL;
	}
	n = strnlen(digits, sizeof(copy));
	if (n == 0 || n >= sizeof(copy)) {
		return PJ_EINVAL;
	}
	for (i = 0; i < n; i++) {
		char c = digits[i];
		if (!((c >= '0' && c <= '9') || c == '*' || c == '#' || (c >= 'A' && c <= 'D'))) {
			return PJ_EINVAL;
		}
	}
	copy_text(copy, sizeof(copy), digits, (int)n);
	pjsua_call_send_dtmf_param_default(&param);
	param.digits = pj_str(copy);
	param.method = PJSUA_DTMF_METHOD_RFC2833;
	status = pjsua_call_send_dtmf(call_id, &param);
	if (status != PJ_SUCCESS) {
		param.method = PJSUA_DTMF_METHOD_SIP_INFO;
		status = pjsua_call_send_dtmf(call_id, &param);
	}
	return status;
}

OPMS_SIP_API int opms_sip_set_mute(int mute)
{
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	/* Slot 0 is the sound device: its level into the bridge is the microphone's. */
	return pjsua_conf_adjust_rx_level(0, mute ? 0.0f : 1.0f);
}

OPMS_SIP_API int opms_sip_hangup_all(void)
{
	int i;
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	for (i = 0; i < PJSUA_MAX_CALLS; i++) {
		tones_stop(i);
	}
	pjsua_call_hangup_all();
	return PJ_SUCCESS;
}

OPMS_SIP_API int opms_sip_audio_device_count(void)
{
	if (!is_owner_thread()) {
		return -PJ_EINVALIDOP;
	}
	return (int)pjmedia_aud_dev_count();
}

OPMS_SIP_API int opms_sip_audio_device_info(int index, char *name, int capacity, int *input_count, int *output_count)
{
	pj_status_t status;
	pjmedia_aud_dev_info info;
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	if (index < 0 || index >= (int)pjmedia_aud_dev_count()) {
		return PJ_EINVAL;
	}
	status = pjmedia_aud_dev_get_info(index, &info);
	if (status != PJ_SUCCESS) {
		return status;
	}
	/* WMME gives names in the ANSI code page: to UTF-8. */
	{
		WCHAR wide[PJMEDIA_AUD_DEV_INFO_NAME_LEN + 1];
		int wide_length = MultiByteToWideChar(CP_ACP, 0, info.name, (int)strnlen(info.name, sizeof(info.name)), wide, PJMEDIA_AUD_DEV_INFO_NAME_LEN);
		if (name != NULL && capacity > 0) {
			int written = wide_length > 0 ? WideCharToMultiByte(CP_UTF8, 0, wide, wide_length, name, capacity - 1, NULL, NULL) : 0;
			name[written > 0 ? written : 0] = '\0';
		}
	}
	if (input_count != NULL) {
		*input_count = (int)info.input_count;
	}
	if (output_count != NULL) {
		*output_count = (int)info.output_count;
	}
	return PJ_SUCCESS;
}

OPMS_SIP_API int opms_sip_audio_set_devices(int capture_index, int playback_index)
{
	int count;
	if (!is_owner_thread()) {
		return PJ_EINVALIDOP;
	}
	count = (int)pjmedia_aud_dev_count();
	if (capture_index < -1 || capture_index >= count || playback_index < -1 || playback_index >= count) {
		return PJ_EINVAL;
	}
	return pjsua_set_snd_dev(capture_index >= 0 ? capture_index : PJMEDIA_AUD_DEFAULT_CAPTURE_DEV,
		playback_index >= 0 ? playback_index : PJMEDIA_AUD_DEFAULT_PLAYBACK_DEV);
}

OPMS_SIP_API int opms_sip_poll_event(int *kind, int *id, int *state, int *code, int *extra, char *text, int capacity)
{
	opms_event *event;
	if (kind == NULL || id == NULL || state == NULL || code == NULL || extra == NULL) {
		return 0;
	}
	ensure_lock();
	EnterCriticalSection(&g_lock);
	if (g_queue_count == 0) {
		LeaveCriticalSection(&g_lock);
		return 0;
	}
	event = &g_queue[g_queue_head];
	*kind = event->kind;
	*id = event->id;
	*state = event->state;
	*code = event->code;
	*extra = event->extra;
	copy_text(text, capacity, event->text, -1);
	g_queue_head = (g_queue_head + 1) % OPMS_QUEUE_SIZE;
	g_queue_count--;
	LeaveCriticalSection(&g_lock);
	return 1;
}
#pragma endregion
