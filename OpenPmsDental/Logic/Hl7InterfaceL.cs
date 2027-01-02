// HL7-GUARD (docs/specs/api-hl7.md, section 5): HL7 Defs and eClinicalWorks ask here before HL7 messages are turned on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Hl7;

namespace OpenPmsDental {
	public static class Hl7InterfaceL {
		///<summary>Whether these messages can be turned on in this version; says why when not. Always without a word while this version saves nothing they write through
		///the OpenPMS API.</summary>
		public static bool MayEnable(Hl7Exchange hl7Exchange) {
			string reason=Hl7InterfaceGuard.GetReasonNotToEnable(hl7Exchange);
			if(reason=="") {
				return true;
			}
			MessageBox.Show(reason);
			return false;
		}

		///<summary>Sends a charge through the OpenPMS API. Null when it is refused or gets no answer; staff then read the reason after textNotSent, or after textMaybeSent when it may have been sent all the same. What was
		///sent before, perhaps from another computer, is no failure: staff read the API's words alone, and the caller says nothing of a send (IsSentBefore).</summary>
		public static Hl7ChargeSent? TrySendCharges(IWin32Window owner,string textNotSent,string textMaybeSent,Func<Hl7ChargeSent> funcSend) {
			try {
				return funcSend();
			}
			catch(ApiException ex) when(ex.Code==Hl7Calls.CodeAlreadySent) {
				MessageBox.Show(owner,OpenPmsDentalBusiness.ClaimsAreaRouted.GetUserText(ex));//names the procedure
				return new Hl7ChargeSent(isSent:false,isEarlierSent:false,isSentBefore:true);
			}
			catch(OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException ex) when(ex.Code==Hl7Calls.CodeEarlierTryUnknown) {//staff said No; a question of the API that nobody was asked is shown below
				return null;
			}
			catch(ApiException ex) {
				ApiLog.Write("HL7: a charge was not sent, or no answer came: "+ex.ToLogLine());
				MessageBox.Show(owner,Hl7Calls.GetTextNotSent(ex,textNotSent,textMaybeSent)+"\r\n\r\n"+OpenPmsDentalBusiness.ClaimsAreaRouted.GetUserText(ex));
				return null;
			}
		}


		///<summary>After a charge: which of these procedures had gone before and are not in the message; "" for none.</summary>
		public static string GetTextOfSentBefore(Hl7ChargeSent hl7ChargeSent,List<Procedure> listProcedures) {
			List<string> listNames=listProcedures.FindAll(x => hl7ChargeSent.ListProcNumsSentBefore.Contains(x.ProcNum))
				.ConvertAll(x => ProcedureCodes.GetStringProcCode(x.CodeNum)+(string.IsNullOrEmpty(x.ToothNum) ? "" : " #"+Tooth.Display(x.ToothNum))+(string.IsNullOrEmpty(x.Surf) ? "" : " "+x.Surf)+", "+x.ProcDate.ToShortDateString());
			return listNames.Count==0 ? "" : Lan.g("Hl7InterfaceL","These procedures had gone before and were not sent again:")+"\r\n"+string.Join("\r\n",listNames);
		}

		///<summary>What became of a message, for staff.</summary>
		public static string GetTextOfStatus(HL7MessageStatus hL7MessageStatus) {
			return Lan.g("Hl7InterfaceL",hL7MessageStatus switch {
				HL7MessageStatus.OutPending => "To Be Sent",
				HL7MessageStatus.OutSent => "Sent",
				HL7MessageStatus.OutFailed => "Not Sent",
				HL7MessageStatus.InProcessed => "Processed",
				HL7MessageStatus.InFailed => "Not Processed",
				_ => hL7MessageStatus.ToString(),
			});
		}

		///<summary>For funcAskTooOld of Hl7Calls.SendCharges.</summary>
		public static bool AskTooOld(IWin32Window owner,string question) {
			return MessageBox.Show(owner,question,"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

	}
}
