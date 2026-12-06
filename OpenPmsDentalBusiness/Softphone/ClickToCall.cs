// Click to call (CRM-3c, docs/specs/click-to-call.md, sections 5 and 7.1): what one call control calls (CallTarget), a patient's numbers in
// one order everywhere (CallTargets), the dialer the windows' controls use (IClickToCallDialer, its state: absent, not registered or ready)
// and the main window that holds it (IClickToCallHost). No window and no database here; no static mutable state.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Softphone {
	///<summary>What the call controls show (section 3): absent when this workstation's softphone is off, not installed or its settings refused
	///(every window exactly as without click to call); not registered (shown disabled with the reason); ready.</summary>
	public enum ClickToCallState {
		Absent,
		NotRegistered,
		Ready,
	}

	///<summary>One number a control or a menu item calls.</summary>
	public sealed class CallTarget {
		public CallTarget(CallKind kind,string? text,long patNum=0) {
			Kind=kind;
			Text=text??"";
			PatNum=patNum;
			Number=CallNumber.Parse(Text,kind);
		}

		public CallKind Kind { get; }
		///<summary>The stored text (the patient's HmPhone, the carrier's Phone, ...).</summary>
		public string Text { get; }
		///<summary>The patient whose number it is; 0 when it is not a patient's (a carrier, a lab, a referral, ...).</summary>
		public long PatNum { get; }
		public CallNumber Number { get; }
		public bool IsValid => Number.IsValid;
		///<summary>"Call Home (555)555-0123": the menu item's words; "" when the number does not parse.</summary>
		public string MenuText => Number.IsValid ? CallNumber.GetCallText(Kind,Number.DisplayText) : "";
	}

	///<summary>The numbers of a patient, in the one order every window offers them.</summary>
	public static class CallTargets {
		///<summary>The patient's numbers: the preferred contact method first, then Wireless, Home, Work, the emergency contact; empty numbers,
		///numbers that do not parse and repeated numbers (the same digits) left out.</summary>
		public static List<CallTarget> ForPatient(string? hmPhone,string? wkPhone,string? wirelessPhone,string? icePhone,ContactMethod preferred,long patNum) {
			List<CallTarget> listTargets=new List<CallTarget>();
			CallKind? kindPreferred=null;
			if(preferred==ContactMethod.HmPhone) {
				kindPreferred=CallKind.Home;
			}
			else if(preferred==ContactMethod.WkPhone) {
				kindPreferred=CallKind.Work;
			}
			else if(preferred==ContactMethod.WirelessPh || preferred==ContactMethod.TextMessage) {
				kindPreferred=CallKind.Wireless;
			}
			List<CallKind> listKinds=new List<CallKind> { CallKind.Wireless,CallKind.Home,CallKind.Work,CallKind.EmergencyContact };
			if(kindPreferred!=null) {
				listKinds.Remove(kindPreferred.Value);
				listKinds.Insert(0,kindPreferred.Value);
			}
			foreach(CallKind kind in listKinds) {
				string? text=kind==CallKind.Home ? hmPhone : kind==CallKind.Work ? wkPhone : kind==CallKind.Wireless ? wirelessPhone : icePhone;
				CallTarget callTarget=new CallTarget(kind,text,patNum);
				if(!callTarget.IsValid || listTargets.Any(x => x.Number.Digits==callTarget.Number.Digits && x.Number.Extension==callTarget.Number.Extension)) {
					continue;
				}
				listTargets.Add(callTarget);
			}
			return listTargets;
		}

		///<summary>ForPatient for a patient and, when known, the patient's note (the emergency contact's phone).</summary>
		public static List<CallTarget> ForPatient(Patient? patient,PatientNote? patientNote=null) {
			if(patient==null) {
				return new List<CallTarget>();
			}
			return ForPatient(patient.HmPhone,patient.WkPhone,patient.WirelessPhone,patientNote?.ICEPhone,patient.PreferContactMethod,patient.PatNum);
		}

		///<summary>One target, or none when text does not parse: for a list of one number.</summary>
		public static List<CallTarget> ForNumber(CallKind kind,string? text,long patNum=0) {
			CallTarget callTarget=new CallTarget(kind,text,patNum);
			return callTarget.IsValid ? new List<CallTarget> { callTarget } : new List<CallTarget>();
		}
	}

	///<summary>What the call controls call (section 7.1). Its members are called on the UI thread; StateChanged is raised there.</summary>
	public interface IClickToCallDialer {
		ClickToCallState State { get; }
		///<summary>Raised when State changes (the softphone turned on or off, registered or not).</summary>
		event EventHandler? StateChanged;
		///<summary>Places the call (no confirmation: the softphone window comes forward with Hang up). False when nothing was placed: not ready,
		///or the number does not parse (logged with sourceWindow and the kind only, never the number).</summary>
		bool Dial(CallTarget callTarget,string sourceWindow);
	}

	///<summary>The main window: holds the dialer in an instance field. The call controls find it among the open windows.</summary>
	public interface IClickToCallHost {
		IClickToCallDialer? ClickToCallDialer { get; }
	}

	///<summary>The words of the controls' tool tips and accessible descriptions (section 9).</summary>
	public static class ClickToCallTexts {
		public const string NotRegistered="The phone is not connected to the phone system. See Phone in the main menu.";
		public const string KeyHint="Ctrl+Enter";
		public const string AccessibleField="Ctrl+Enter calls this number";

		///<summary>The tool tip of a call button for target in state: "Call (555)555-0123 (Ctrl+Enter)", the reason it is disabled, or "" when
		///the control is absent.</summary>
		public static string GetToolTip(ClickToCallState state,CallTarget? callTarget,bool hasKey) {
			if(state==ClickToCallState.Absent) {
				return "";
			}
			if(state==ClickToCallState.NotRegistered) {
				return NotRegistered;
			}
			if(callTarget==null || !callTarget.IsValid) {
				return CallNumber.TextNoNumber;
			}
			return CallNumber.GetCallText(callTarget.Kind==CallKind.Extension ? CallKind.Extension : CallKind.Other,callTarget.Number.DisplayText)
				+(hasKey ? " ("+KeyHint+")" : "");
		}
	}
}
