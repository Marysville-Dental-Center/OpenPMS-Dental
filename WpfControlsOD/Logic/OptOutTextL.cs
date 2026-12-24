// THREE-SETTINGS (docs/specs/settings-made-to-work.md, section 2): the text that confirms to a patient that staff turned their texts off, as the windows show it: whether the
// API sends it, and after a save, why it did not go.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public static class OptOutTextL {
		///<summary>Tests only: takes the message instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }

		///<summary>Tests only: the capabilities, in place of those of the session.</summary>
		public static Func<SystemCapabilities?>? FuncGetCapabilitiesOverride { get; set; }

		///<summary>Whether a save of Edit Patient can send it: the API saves the patient, and says that it sends the text. Asks nothing of the API.</summary>
		public static bool IsServed() {
			if(PatientCalls.IsDirect()) {
				return false;
			}
			if(FuncGetCapabilitiesOverride!=null) {
				return OptOutTexts.IsServed(FuncGetCapabilitiesOverride());
			}
			return ApiConnection.GetAddress()!=null && OptOutTexts.IsServed(ApiConnection.GetCapabilities());
		}

		///<summary>State and Reason of the answer's OptOutText, null when it has none. Shows nothing when the text went or none was due. The save is done whatever this says.</summary>
		public static void Show(string? state,string? reason) {
			string message=OptOutTexts.GetMessage(state,reason);
			if(message=="") {
				return;
			}
			if(ActionShowOverride!=null) {
				ActionShowOverride(message);
				return;
			}
			MsgBox.Show(message);
		}
	}
}
