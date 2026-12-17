// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): the attachment prompt at completion. After the procedures of a user action
// are completed (MaterialsUsedL collects InventoryTracking.ProcCompleted from every completion path: Chart's Set Complete, Edit Procedure,
// the appointment's Set Complete, the Account module), when the OpenPMS API is set up and the signed-in user is linked to a provider: the
// procedures of that provider billed to insurance whose attachments wait for the provider (Needed or Draft) are read in the background, and
// Attachments for the Claim opens once for them (per patient). Anyone else is asked nothing; the API not serving them, not set up or not
// answering asks nothing and blocks nothing (owner, 2026-12-16: "Provider only").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using Task=System.Threading.Tasks.Task;
using ApiConnection=OpenPmsDentalBusiness.Api.ApiConnection;
using ApiLog=OpenPmsDentalBusiness.Api.ApiLog;
using ProcedureAttachmentsClient=OpenPmsDentalBusiness.Api.Clearinghouse.ProcedureAttachmentsClient;

namespace OpenPmsDental {
	public static class ProcedureAttachmentsPromptL {
		///<summary>On the UI thread, after a user action completed listProcNums (owner: the window the user worked in). Returns at once: the reads
		///run in the background and the window opens later, only when a procedure of the signed-in user's provider waits for its attachments.
		///</summary>
		public static void Prompt(Form? owner,List<long> listProcNums) {
			long userProvNum=Security.CurUser?.ProvNum??0;
			if(userProvNum<=0 || listProcNums.Count==0 || ApiConnection.GetAddress()==null) {
				return;//a user linked to no provider is asked nothing; the API not set up: nothing to ask
			}
			_=PromptAsync(owner,listProcNums.ToList(),userProvNum);
		}

		private static async Task PromptAsync(Form? owner,List<long> listProcNums,long userProvNum) {
			try {
				ProcedureAttachmentsClient procedureAttachmentsClient=new ProcedureAttachmentsClient(ApiConnection.GetSession);
				List<ProcedureAttachmentsWindowData> listData=await Task.Run(() => ProcedureAttachmentsWindowData.LoadForPrompt(procedureAttachmentsClient,
					ApiConnection.GetCapabilitiesOpening,listProcNums,userProvNum,FormProcedureAttachments.GetToothText));
				foreach(ProcedureAttachmentsWindowData data in listData) {
					if(Application.OpenForms.OfType<FormProcedureAttachments>().Any()) {
						return;//one is open already (the work list's, or an earlier prompt's): the rest stay on the work list
					}
					IWin32Window? ownerNow=owner!=null && !owner.IsDisposed && owner.Visible ? owner : Form.ActiveForm;
					FormProcedureAttachments.ShowForData(ownerNow,data,procedureAttachmentsClient);
				}
			}
			catch(Exception ex) {//the prompt is a convenience: whatever fails, nothing is asked and nothing blocks; the work list still has them
				ApiLog.Write("CH-AUTO-3: the attachment prompt for procedures "+string.Join(",",listProcNums)+" did not open: "+ex.GetType().Name);
			}
		}
	}
}
