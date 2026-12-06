// The softphone's native library as the engine sees it (docs/specs/crm.md, section 4.1.3): the flat functions of opms_sip.dll
// (native/softphone/opms_sip.h). SipLibrary is the real one; the tests also use a fake.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Softphone {
	///<summary>The functions of opms_sip.dll. Every member but ApiVersion, PjsipVersion and StatusText must be called on the one thread that called
	///Init (SoftphoneEngine's thread). Return values are PJSIP status codes: 0 is success.</summary>
	public interface ISipLibrary {
		int ApiVersion();
		string PjsipVersion();
		string StatusText(int status);
		int Init(int logLevel,bool isNullAudio);
		int Shutdown();
		int HandleEvents(int msec);
		int TransportCreate(SipTransportKind kind,int port,string bindAddress,bool verifyServer,out int transportId,out int boundPort);
		int AccountAdd(string server,int port,int transportId,SipTransportKind kind,string user,string password,SipSrtpMode srtpMode,bool secureSignaling,
			bool doRegister,out int accountId);
		int AccountRemove(int accountId);
		int AccountSetRegistration(int accountId,bool renew);
		int CallMake(int accountId,string uri,out int callId);
		int CallAnswer(int callId,int code);
		int CallHangup(int callId,int code);
		int CallHold(int callId);
		int CallUnhold(int callId);
		int CallTransfer(int callId,string uri);
		int CallDtmf(int callId,string digits);
		int SetMute(bool isMuted);
		int HangupAll();
		IReadOnlyList<SoftphoneAudioDevice> GetAudioDevices();
		int SetAudioDevices(int captureIndex,int playbackIndex);
		///<summary>The next event, or false when there is none.</summary>
		bool PollEvent(out SipEvent sipEvent);
	}

	///<summary>The shim's interface version this layer speaks (OPMS_SIP_API_VERSION).</summary>
	public static class SipApi {
		public const int Version=1;
		///<summary>PJ_SUCCESS.</summary>
		public const int Success=0;
	}

	public enum SipTransportKind {
		Udp=0,
		Tcp=1,
		Tls=2,
	}

	public enum SipSrtpMode {
		Off=0,
		Optional=1,
		Mandatory=2,
	}

	///<summary>OPMS_SIP_EV_*.</summary>
	public enum SipEventKind {
		None=0,
		RegistrationState=1,
		IncomingCall=2,
		CallState=3,
		CallMedia=4,
		Dtmf=5,
		TransferStatus=6,
		TransferRequest=7,
		Log=8,
	}

	///<summary>OPMS_SIP_CALL_*, in the order a call goes through them.</summary>
	public enum SipCallState {
		Null=0,
		Calling=1,
		Incoming=2,
		Early=3,
		Connecting=4,
		Confirmed=5,
		Disconnected=6,
	}

	///<summary>OPMS_SIP_MEDIA_*.</summary>
	public enum SipMediaState {
		None=0,
		Active=1,
		LocalHold=2,
		RemoteHold=3,
		Error=4,
	}

	///<summary>One event of the shim's queue (opms_sip_poll_event); what Id, State, Code and Extra mean depends on Kind (opms_sip.h).</summary>
	public struct SipEvent {
		public SipEventKind Kind;
		public int Id;
		public int State;
		public int Code;
		public int Extra;
		public string Text;

		public SipEvent(SipEventKind kind,int id,int state,int code,int extra,string text) {
			Kind=kind;
			Id=id;
			State=state;
			Code=code;
			Extra=extra;
			Text=text??"";
		}
	}

	///<summary>An audio device: its index in the library's list, its name and whether it records and plays.</summary>
	public sealed class SoftphoneAudioDevice {
		public int Index { get; }
		public string Name { get; }
		public int InputCount { get; }
		public int OutputCount { get; }

		public SoftphoneAudioDevice(int index,string name,int inputCount,int outputCount) {
			Index=index;
			Name=name??"";
			InputCount=inputCount;
			OutputCount=outputCount;
		}

		public bool IsInput => InputCount>0;
		public bool IsOutput => OutputCount>0;

		public override string ToString() {
			return Name;
		}
	}
}
