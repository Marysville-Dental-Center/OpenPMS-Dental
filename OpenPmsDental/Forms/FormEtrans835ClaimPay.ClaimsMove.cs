// CLAIMS-MOVE-6 follow-up (docs/specs/claims-move-program.md, G18): the ERA claim payment window with the claims area served by the OpenPMS API.
// The window opens on the rows previewEraClaim answered (EtransL.ImportEraClaimData); its Save is receiveEraClaim and its Split Procs
// splitEraClaim, each with the window's rows as edited (a row the preview made named by its key). The window's own checks of the grid stay here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ApiOperations=OpenPmsDentalBusiness.Api.ApiOperations;

namespace OpenPmsDental {
	public partial class FormEtrans835ClaimPay {
		///<summary>Save through receiveEraClaim (its questions asked as the program asks them, the medical EOB's too: G26). False when refused (shown
		///in the API's words) or a question was cancelled: nothing was written and the window stays open. After the save, a medical EOB file picked
		///during the questions is attached (createClaimAttach).</summary>
		private bool SaveRouted() {
			Cursor=Cursors.WaitCursor;
			MedicalEobAsking medicalEobAsking=MedicalEobL.MakeAsking(ClaimsApiQuestionL.Ask);
			//CLAIMS-MOVE-13 (S1): each row's other columns the Claim Procedure window changed, against the rows as the window opened.
			bool isReceived=ClaimsPaymentRouted.ReceiveEraClaim(EraClaimPayRouted!,ListClaimProcs,checkIncludeWOPercCoPay.Checked,medicalEobAsking.Ask,
				out string errorText,_listClaimProcsOld,text => ClaimL.AskSaveAgain(this,text));
			Cursor=Cursors.Default;
			if(!isReceived && errorText!="") {
				MessageBox.Show(this,errorText);
			}
			if(isReceived) {
				MedicalEobL.AttachPicked(medicalEobAsking);
			}
			return isReceived;
		}

		///<summary>Split Procs through splitEraClaim. False when refused or cancelled (the refusal shown; for a preauthorization whose rows the API set
		///back to Preauth, the rows set so here too and the grid filled again, as ClaimL.ClaimIsValid leaves them). True when split: the claim's totals
		///read back as Claims.InsertSplitClaim leaves them in memory.</summary>
		private bool SplitProcsRouted(List<ClaimProc> listClaimProcsSelected) {
			long claimNumNew=ClaimsPaymentRouted.SplitEraClaim(EraClaimPayRouted!,ListClaimProcs,listClaimProcsSelected,ClaimsApiQuestionL.Ask,
				out string errorText,out bool isClaimProcsChanged,_listClaimProcsOld);
			if(claimNumNew==0) {
				if(isClaimProcsChanged) {
					listClaimProcsSelected.ForEach(x => x.Status=ClaimProcStatus.Preauth);
					FillGridProcedures();
				}
				if(errorText!="") {
					MessageBox.Show(this,errorText);
				}
				return false;
			}
			if(EraClaimPayRouted!.Facts==null) {//READS-DEPOSITS: else nothing here goes by the claim's totals
				ClaimsPaymentRouted.ReadSplitTotals(_claim);
			}
			return true;
		}

		private bool _areRowsWhole;

		///<summary>READS-DEPOSITS: read through the OpenPMS API, the rows have what this window shows. Before the first one is opened in its own window the claim is read, for their other columns, and
		///the coverages. False: it could not be read, which was said.</summary>
		private bool Reads_CompleteRows() {
			if(EraClaimPayRouted?.Facts==null || _areRowsWhole) {
				return true;
			}
			ClaimEditData? claimEditData=EraL.Wait(Lan.g(this,"Reading the claim..."),() => ClaimReads.Read(_claim.ClaimNum)
				??throw new ApiException(ApiOperations.GetClaimEdit.OperationId,404,"not_found","",Lan.g(this,"The claim has been deleted.")));
			if(claimEditData==null) {
				return false;
			}
			EraClaimPayRouted.Facts.Complete(claimEditData.Claim,claimEditData.LoadData.ListClaimProcs.FindAll(x => x.ClaimNum==_claim.ClaimNum),EraClaimPayRouted.InsPayPlanNum,
				ListClaimProcs.Concat(_listClaimProcsOld));
			_listInsPlans=claimEditData.LoadData.ListInsPlans;
			_listInsSubs=claimEditData.LoadData.ListInsSubs;
			_listPatPlans=claimEditData.LoadData.ListPatPlans;
			_family=new Family(claimEditData.ListPeople.ToList());
			_areRowsWhole=true;
			return true;
		}
	}
}
