// "Create Preauth Now" from the Chart module's preauthorization reminder (Open Dental 26.1, feature v26_1-lists-carrier-preauth-flags, package
// M2-CARRIER in docs/specs/port-backlog.md). Builds the preauthorization claim the same way the Treatment Plan module's PreAuthorization button
// does (ControlTreat.ToolBarMainPreAuth_Click), for procedures and a plan that are already known, then opens it in Edit Claim. ControlTreat.cs is
// not changed: its toolbar method depends on its grids, so the steps are repeated in PreAuthClaims (business), which the program's own
// predeterminations share (PREDET-2).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public class PreAuthL {
		///<summary>Creates one preauthorization per insurance plan named in the reminder, in plan order (primary first), and opens each in Edit Claim.
		///Returns true when at least one was saved, so the caller refreshes. Stops at the first plan whose checks fail or whose claim is cancelled.</summary>
		public static bool CreatePreAuths(Patient patient,Family family,List<PreAuthNeed> listPreAuthNeeds) {
			if(patient==null || listPreAuthNeeds.IsNullOrEmpty()) {
				return false;
			}
			bool isAnySaved=false;
			List<IGrouping<long,PreAuthNeed>> listGroups=listPreAuthNeeds
				.OrderBy(x => x.Ordinal)
				.GroupBy(x => x.InsSubNum)
				.ToList();
			for(int i=0;i<listGroups.Count;i++) {
				List<long> listProcNums=listGroups[i].Select(x => x.ProcNum).Distinct().ToList();
				PreAuthNeed preAuthNeed=listGroups[i].First();
				if(!CreatePreAuth(patient,family,listProcNums,preAuthNeed.PlanNum,preAuthNeed.InsSubNum)) {
					break;
				}
				isAnySaved=true;
			}
			return isAnySaved;
		}

		///<summary>Creates a preauthorization claim for the procedures and the patient's plan (PlanNum and InsSubNum), with a preauth claimproc for
		///each procedure, then opens Edit Claim as a new claim (cancel deletes it). The checks are the ones of the Treatment Plan module's
		///PreAuthorization button. Returns true when the claim was saved.</summary>
		public static bool CreatePreAuth(Patient patient,Family family,List<long> listProcNums,long planNum,long insSubNum) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return false;
			}
			//PREDET-2: the rows are made by PreAuthClaims.Create, shared with the predeterminations the program makes by itself.
			PreAuthClaimResult preAuthClaimResult=PreAuthClaims.Create(patient,family,listProcNums,planNum,insSubNum,
				x => MsgBox.Show(MsgBoxButtons.OKCancel,x));
			if(preAuthClaimResult.Reason!="") {
				MsgBox.Show(preAuthClaimResult.Reason);
				return false;
			}
			if(preAuthClaimResult.Claim==null) {
				return false;//The $0 question was answered Cancel.
			}
			if(preAuthClaimResult.ListProcNumsLeft.Count>0) {
				MsgBox.Show(Lan.g("ContrTreat","Only the first 7 procedures will be selected.  You will need to create another preauth for the remaining procedures."));
			}
			Claim claim=preAuthClaimResult.Claim;
			using FormClaimEdit formClaimEdit=new FormClaimEdit(claim,patient,family);
			formClaimEdit.IsNew=true;//Cancel deletes the claim.
			formClaimEdit.ShowDialog();
			return formClaimEdit.DialogResult==System.Windows.Forms.DialogResult.OK;
		}
	}
}
