// What the softphone window offers in a given state (docs/specs/crm.md, section 4.1.5), worked out without a window so it is tested
// without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Softphone {
	///<summary>The softphone window's buttons and texts for the registration, the calls and the number typed.</summary>
	public sealed class SoftphonePanelState {
		///<summary>The call the window's buttons act on: one ringing here first, else the newest one; null when there is none.</summary>
		public SoftphoneCall? CurrentCall { get; private set; }
		public bool CanCall { get; private set; }
		public bool CanAnswer { get; private set; }
		public bool CanHangup { get; private set; }
		public bool CanHold { get; private set; }
		///<summary>"Hold" or "Resume".</summary>
		public string HoldText { get; private set; }="Hold";
		public bool CanTransfer { get; private set; }
		public bool CanMute { get; private set; }
		///<summary>"Mute" or "Unmute".</summary>
		public string MuteText { get; private set; }="Mute";
		///<summary>True while a call is connected: the dial pad sends tones instead of typing the number.</summary>
		public bool IsDialPadTones { get; private set; }
		public string RegistrationText { get; private set; }="";
		///<summary>The current call's number, name and status ("" without a call).</summary>
		public string CallText { get; private set; }="";

		public static SoftphonePanelState Compute(bool isRunning,SoftphoneRegistration registration,IReadOnlyList<SoftphoneCall> listCalls,string numberText,
			bool isMuted,DateTime nowUtc,SipTransportKind transport=SipTransportKind.Udp)
		{
			SoftphonePanelState state=new SoftphonePanelState();
			List<SoftphoneCall> listLive=(listCalls??new List<SoftphoneCall>()).Where(x => !x.IsEnded).ToList();
			SoftphoneCall? current=listLive.FirstOrDefault(x => x.IsRingingHere)??listLive.LastOrDefault();
			state.CurrentCall=current;
			bool hasNumber=DialString.Normalize(numberText)!=null;
			state.RegistrationText=isRunning ? registration.GetText(transport) : "The softphone is off";
			state.CanCall=isRunning && hasNumber && !listLive.Any(x => x.IsConnected && x.Status==SoftphoneCallStatus.Connected);
			if(current==null) {
				state.CallText=isRunning ? "No call" : "";
				return state;
			}
			state.CanAnswer=current.IsRingingHere;
			state.CanHangup=true;
			state.CanHold=current.Status==SoftphoneCallStatus.Connected || current.Status==SoftphoneCallStatus.OnHold;
			state.HoldText=current.Status==SoftphoneCallStatus.OnHold ? "Resume" : "Hold";
			state.CanTransfer=current.IsConnected && hasNumber;
			state.CanMute=current.IsConnected;
			state.MuteText=isMuted ? "Unmute" : "Mute";
			state.IsDialPadTones=current.Status==SoftphoneCallStatus.Connected;
			string who=current.Number;
			if(current.DisplayName!="") {
				who=current.Number=="" ? current.DisplayName : current.DisplayName+" ("+current.Number+")";
			}
			if(who=="") {
				who=CallerView.TextNumberNoCallerId;//CRM-3b: "No caller ID", as the notice says
			}
			string duration=current.GetDurationText(nowUtc);
			state.CallText=who+": "+current.GetStatusText()+(duration=="" ? "" : " "+duration);
			if(listLive.Count>1) {
				state.CallText+=" (+"+(listLive.Count-1).ToString(System.Globalization.CultureInfo.InvariantCulture)+" more)";
			}
			return state;
		}
	}
}
