// READS-REPORTS (docs/port-notes/READS-REPORTS.md, "New Claims in Procedures Not Billed"): New Claims with the report read and the claims made through the OpenPMS API: the groups come from the list's own answer
// (ProcsNotBilledGroups), and each is one request, createClaimsFromProcedures. Off in this build, where the window reads each patient and makes the claims itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDental {
	public partial class FormRpProcNotBilledIns {
		private const int PROCS_MAX_CANADA=7;
		///<summary>The rows of the list that is shown, by procedure. Empty when the database was read.</summary>
		private Dictionary<long,ReportAnswerRow> _dictAnswerRows=new Dictionary<long,ReportAnswerRow>();

		///<summary>Whether New Claims goes through the API. Null, having said why, when nobody can say so now.</summary>
		private bool? IsNewClaimsRouted() {
			if(!ReportRuns.IsByApi("ProcsNotBilled")) {
				return false;
			}
			try {
				return ApiClaims.IsClaimsAreaServed();
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return null;
			}
		}

		private void NewClaims_Routed() {
			HashSet<int> hashSetSelected=gridMain.SelectedIndices.ToHashSet();
			List<ProcOfNotBilled> listProcs=new List<ProcOfNotBilled>();
			try {
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					ProcOfNotBilled procOfNotBilled=ProcOfNotBilled.FromAnswer(_dictAnswerRows[PIn.Long(((DataRow)gridMain.ListGridRows[i].Tag)["ProcNum"].ToString())],PrefC.HasClinicsEnabled);
					procOfNotBilled.IsSelected=hashSetSelected.Contains(i);
					listProcs.Add(procOfNotBilled);
				}
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("ProcsNotBilled",ex);
				return;
			}
			if(listProcs.Exists(x => x.IsSelected && x.IsPatientGone)) {
				MsgBox.Show(this,"No claim is made for a procedure whose patient no longer exists.");
				listProcs.FindAll(x => x.IsPatientGone).ForEach(x => x.IsSelected=false);
				if(!listProcs.Exists(x => x.IsSelected)) {
					return;
				}
			}
			DateTime dateLocked=GroupPermissions.GetDateRestrictedForPermission(EnumPermType.NewClaimsProcNotBilled,Security.CurUser.GetGroups(true).Select(x => x.UserGroupNum).ToList());
			List<ProcsNotBilledGroup> listGroups=ProcsNotBilledGroups.Make(listProcs,dateLocked,checkAutoGroupProcs.Checked,isByClinic:PrefC.HasClinicsEnabled,isByPlace:!PrefC.GetBool(PrefName.EasyHidePublicHealth),
				procsMax:CultureInfo.CurrentCulture.Name.EndsWith("CA",StringComparison.Ordinal) ? PROCS_MAX_CANADA : 0);
			if(!ConfirmNewClaims(listGroups.Sum(x => x.CountClaims),listProcs.Count(x => x.Date<=dateLocked))) {
				return;
			}
			int countMade=0;
			string claimErrors="";
			long patNumHeading=0;//the patient whose name the last error stands under
			Cursor=Cursors.WaitCursor;
			try {
				foreach(ProcsNotBilledGroup group in listGroups) {
					string error=MakeClaims(group,ref countMade);
					if(error!="") {
						claimErrors+=(patNumHeading==group.PatNum ? "\t\t" : group.PatNum+" "+group.PatientName+" - ")+error+"\r\n";
						patNumHeading=group.PatNum;
					}
				}
			}
			finally {
				Cursor=Cursors.Default;
			}
			FillGrid();
			if(countMade>0) {
				OnPostClaimCreation?.Invoke();
			}
			if(claimErrors!="") {
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(claimErrors);
				msgBoxCopyPaste.ShowDialog();
			}
			MessageBox.Show(Lan.g(this,"Number of claims created")+": "+countMade);
		}

		///<summary>The claims of one group, in one request. Returns why one was not made, "" when nothing was refused.</summary>
		private static string MakeClaims(ProcsNotBilledGroup group,ref int countMade) {
			CreateClaimsFromProceduresRequest request=ApiClaims.SetHasClaims(ApiClaims.MakeCreateRequest(group.PatNum,group.ProcNums,"P",0,0,null,ApiClaims.SourceProcNotBilled),
				group.HasPriClaim,group.HasSecClaim,group.HasTertiaryClaim);
			ClaimsRoutedCreate claimsRoutedCreate=ClaimsAreaRouted.CreateClaims(request,ClaimsApiQuestionL.Ask,isReadBack:false);
			if(claimsRoutedCreate.IsCancelled) {
				return "";
			}
			claimsRoutedCreate.ListMessages.ForEach(x => MsgBox.Show(x));
			countMade+=claimsRoutedCreate.ListClaims.Count;
			if(claimsRoutedCreate.ErrorText!="") {
				return Lan.g("ClaimL","Claim Error")+": "+claimsRoutedCreate.ErrorText;
			}
			if(claimsRoutedCreate.PartialErrorText!="") {
				return (claimsRoutedCreate.PartialErrorTitle!="" ? claimsRoutedCreate.PartialErrorTitle : Lan.g("ClaimL","Claim Error"))+": "+claimsRoutedCreate.PartialErrorText;
			}
			return "";
		}
	}
}
