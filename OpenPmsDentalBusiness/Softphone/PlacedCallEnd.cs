// CRM-3b (docs/specs/crm.md, section 13.5): why a reported call ended, from its last SIP status and who ended it; and the line text of 13.7 as
// the softphone window shows it. No type of the OpenPMS API here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness.Softphone {
	public static class PlacedCallEnd {
		///<summary>13.5's table. lastCode: the call's last SIP status (0 when the transport failed before any answer); wasConnected: it was answered;
		///isEndedHere: staff hung up or declined it, or the program closed with it up; isTransferred: a blind transfer of it succeeded.</summary>
		public static PlacedCallEndReason From(int lastCode,bool wasConnected,bool isEndedHere,bool isTransferred) {
			if(isTransferred) {
				return PlacedCallEndReason.HungUp;//the specification has no Transferred; the phone system's history shows the transfer
			}
			if(wasConnected) {
				if(isEndedHere) {
					return PlacedCallEndReason.HungUp;
				}
				if(lastCode==408 || lastCode==503 || lastCode>=500 && lastCode<600) {
					return PlacedCallEndReason.Failed;//the transport or the phone system failed during the call
				}
				return PlacedCallEndReason.TheyHungUp;
			}
			if(isEndedHere) {
				return PlacedCallEndReason.NoAnswer;//staff ended a call that never connected
			}
			switch(lastCode) {
				case 486:
				case 600:
					return PlacedCallEndReason.Busy;
				case 408:
				case 480:
				case 487:
					return PlacedCallEndReason.NoAnswer;
				case 603:
					return PlacedCallEndReason.Declined;
				case 404:
				case 484:
				case 604:
					return PlacedCallEndReason.BadNumber;
			}
			if(lastCode>=400 && lastCode<500 || lastCode>=600 && lastCode<700) {
				return PlacedCallEndReason.Refused;
			}
			return PlacedCallEndReason.Failed;//no answer from the transport, a 5xx, or anything else
		}
	}

	///<summary>The softphone window's line row (13.7): the text, and whether a line is not working (the row then shows in the theme's Warning
	///colour, with the line's problem at its end).</summary>
	public sealed class SoftphoneLineText {
		public SoftphoneLineText(string text,bool isWarning) {
			Text=text??"";
			IsWarning=isWarning;
		}

		public string Text { get; }
		public bool IsWarning { get; }
	}
}
