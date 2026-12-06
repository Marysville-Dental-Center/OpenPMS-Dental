// What the softphone shows of a call and of its registration (docs/specs/crm.md, section 4.1.3): immutable snapshots the engine hands to
// the program's thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Softphone {
	public enum SoftphoneCallDirection {
		///<summary>This softphone placed it.</summary>
		Outgoing,
		///<summary>The phone system offered it to this softphone.</summary>
		Incoming,
		///<summary>This softphone placed it because the other side transferred us (REFER).</summary>
		Transferred,
	}

	///<summary>A call as a person sees it.</summary>
	public enum SoftphoneCallStatus {
		///<summary>Placed, no answer from the other side yet.</summary>
		Calling,
		///<summary>Placed, the other side rings.</summary>
		RingingRemote,
		///<summary>Offered to this softphone, not answered yet.</summary>
		RingingHere,
		Connecting,
		Connected,
		///<summary>This softphone put the call on hold.</summary>
		OnHold,
		///<summary>The other side put the call on hold.</summary>
		HeldByOtherSide,
		Ended,
	}

	public enum SoftphoneRegistrationState {
		///<summary>The softphone is off or not started.</summary>
		Off,
		Registering,
		Registered,
		///<summary>The phone system refused the registration or did not answer.</summary>
		Failed,
		///<summary>Unregistered on request.</summary>
		Unregistered,
	}

	///<summary>The registration with the phone system. Code is the phone system's SIP status (401 or 403: a wrong user name or password; 408: no
	///answer).</summary>
	public sealed class SoftphoneRegistration {
		public static readonly SoftphoneRegistration Off=new SoftphoneRegistration(SoftphoneRegistrationState.Off,0,"");

		public SoftphoneRegistrationState State { get; }
		public int Code { get; }
		public string Reason { get; }

		public SoftphoneRegistration(SoftphoneRegistrationState state,int code,string reason) {
			State=state;
			Code=code;
			Reason=reason??"";
		}

		///<summary>As GetText, and over TLS a failed connection (no answer at the transport level: 502, 503, 408 or none) says that TLS failed and
		///what to try: the phone system may not offer TLS for third-party devices, or its certificate is not trusted.</summary>
		public string GetText(SipTransportKind transport) {
			if(transport==SipTransportKind.Tls && State==SoftphoneRegistrationState.Failed && (Code==0 || Code==408 || Code==502 || Code==503)) {
				return "The TLS connection to the phone system failed"+(string.IsNullOrEmpty(Reason) ? "" : ": "+Reason)+" ("
					+Code.ToString(System.Globalization.CultureInfo.InvariantCulture)+"). Check its certificate, or choose TCP or UDP if it offers no TLS.";
			}
			return GetText();
		}

		///<summary>What the window shows: "Registered", "Wrong user name or password (401)", ...</summary>
		public string GetText() {
			switch(State) {
				case SoftphoneRegistrationState.Off:
					return "Off";
				case SoftphoneRegistrationState.Registering:
					return "Registering...";
				case SoftphoneRegistrationState.Registered:
					return "Registered";
				case SoftphoneRegistrationState.Unregistered:
					return "Not registered";
				default:
					string code=Code.ToString(System.Globalization.CultureInfo.InvariantCulture);
					if(Code==401 || Code==403 || Code==407) {
						return "Wrong user name or password ("+code+")";
					}
					if(Code==408) {
						return "The phone system does not answer (408)";
					}
					if(Code==0) {
						return string.IsNullOrEmpty(Reason) ? "Not registered" : "Not registered: "+Reason;
					}
					return "Not registered: "+(string.IsNullOrEmpty(Reason) ? "" : Reason+" ")+"("+code+")";
			}
		}
	}

	///<summary>A snapshot of one call.</summary>
	public sealed class SoftphoneCall {
		///<summary>The library's call id: the same for the whole call; reused by a later call after this one ended.</summary>
		public int CallId { get; }
		public SoftphoneCallDirection Direction { get; }
		public SoftphoneCallStatus Status { get; }
		///<summary>The other side's number as CallerId read it ("" when its address had none), or the number dialled.</summary>
		public string Number { get; }
		///<summary>The other side's display name from its address ("" when none). Untrusted, cut and cleaned (CallerId).</summary>
		public string DisplayName { get; }
		///<summary>True when the media is SRTP.</summary>
		public bool IsSecure { get; }
		///<summary>The last SIP status of the call (e.g. 180, 200, 486) and its reason phrase.</summary>
		public int LastCode { get; }
		public string LastReason { get; }
		///<summary>The patient the call was placed for (0: none).</summary>
		public long PatNum { get; }
		public DateTime StartedUtc { get; }
		///<summary>MinValue until connected.</summary>
		public DateTime ConnectedUtc { get; }
		///<summary>MinValue until ended.</summary>
		public DateTime EndedUtc { get; }

		///<summary>CRM-3b (crm.md 13.5): the program's own ID of the call, the same for its whole life and never reused (CallId is the library's
		///slot, which is); its report's Idempotency-Key is made from it, and its caller band is kept by it.</summary>
		public Guid ClientCallKey { get; }
		///<summary>Staff ended or declined it here (Hang up, Decline), or the program closed with it up.</summary>
		public bool IsEndedHere { get; }
		///<summary>A blind transfer of it succeeded (this side then left).</summary>
		public bool IsTransferred { get; }

		public SoftphoneCall(int callId,SoftphoneCallDirection direction,SoftphoneCallStatus status,string number,string displayName,bool isSecure,
			int lastCode,string lastReason,long patNum,DateTime startedUtc,DateTime connectedUtc,DateTime endedUtc,Guid clientCallKey=default,
			bool isEndedHere=false,bool isTransferred=false)
		{
			ClientCallKey=clientCallKey;
			IsEndedHere=isEndedHere;
			IsTransferred=isTransferred;
			CallId=callId;
			Direction=direction;
			Status=status;
			Number=number??"";
			DisplayName=displayName??"";
			IsSecure=isSecure;
			LastCode=lastCode;
			LastReason=lastReason??"";
			PatNum=patNum;
			StartedUtc=startedUtc;
			ConnectedUtc=connectedUtc;
			EndedUtc=endedUtc;
		}

		public bool IsEnded => Status==SoftphoneCallStatus.Ended;
		///<summary>True once the call was connected (ConnectedUtc set), even after it ended.</summary>
		public bool WasConnected => ConnectedUtc!=DateTime.MinValue;
		public bool IsConnected => Status==SoftphoneCallStatus.Connected || Status==SoftphoneCallStatus.OnHold || Status==SoftphoneCallStatus.HeldByOtherSide;
		public bool IsRingingHere => Status==SoftphoneCallStatus.RingingHere;

		///<summary>What the window shows of the status.</summary>
		public string GetStatusText() {
			switch(Status) {
				case SoftphoneCallStatus.Calling: return "Calling...";
				case SoftphoneCallStatus.RingingRemote: return "Ringing...";
				case SoftphoneCallStatus.RingingHere: return "Incoming call";
				case SoftphoneCallStatus.Connecting: return "Connecting...";
				case SoftphoneCallStatus.Connected: return IsSecure ? "Connected (encrypted)" : "Connected";
				case SoftphoneCallStatus.OnHold: return "On hold";
				case SoftphoneCallStatus.HeldByOtherSide: return "Held by the other side";
				default:
					if(LastCode==486 || LastCode==600) {
						return "Busy";
					}
					if(LastCode==603) {
						return "Declined";
					}
					if(LastCode==408 || LastCode==480) {
						return "No answer";
					}
					if(LastCode==404 || LastCode==484) {
						return "Number not found";
					}
					return "Ended";
			}
		}

		///<summary>The connected time as m:ss (h:mm:ss over an hour) at nowUtc, or "" when never connected.</summary>
		public string GetDurationText(DateTime nowUtc) {
			if(ConnectedUtc==DateTime.MinValue) {
				return "";
			}
			DateTime endUtc=EndedUtc==DateTime.MinValue ? nowUtc : EndedUtc;
			TimeSpan span=endUtc-ConnectedUtc;
			if(span<TimeSpan.Zero) {
				span=TimeSpan.Zero;
			}
			System.Globalization.CultureInfo culture=System.Globalization.CultureInfo.InvariantCulture;
			if(span.TotalHours>=1) {
				return ((int)span.TotalHours).ToString(culture)+":"+span.Minutes.ToString("00",culture)+":"+span.Seconds.ToString("00",culture);
			}
			return span.Minutes.ToString(culture)+":"+span.Seconds.ToString("00",culture);
		}
	}

	public sealed class SoftphoneCallEventArgs:EventArgs {
		public SoftphoneCall Call { get; }

		public SoftphoneCallEventArgs(SoftphoneCall call) {
			Call=call;
		}
	}

	public sealed class SoftphoneRegistrationEventArgs:EventArgs {
		public SoftphoneRegistration Registration { get; }

		public SoftphoneRegistrationEventArgs(SoftphoneRegistration registration) {
			Registration=registration;
		}
	}

	///<summary>A DTMF digit the other side sent, or a transfer's progress (Code: the transfer target's SIP status; IsFinal).</summary>
	public sealed class SoftphoneCallInfoEventArgs:EventArgs {
		public int CallId { get; }
		public char Digit { get; }
		public int Code { get; }
		public bool IsFinal { get; }

		public SoftphoneCallInfoEventArgs(int callId,char digit,int code,bool isFinal) {
			CallId=callId;
			Digit=digit;
			Code=code;
			IsFinal=isFinal;
		}
	}
}
