// PARITY (docs/port-notes/MA-ROUTE-PROC.md): Do Not Bill to Ins in Edit Procedure is saved when it is clicked, with the estimates and the procedure's own mark, so
// that the window shows what it does to them. Cancel puts it back as it was: before, the procedure stayed not billed to insurance. Through the OpenPMS API the click
// is kept in the window until Save (FormProcEdit.Routed.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormProcEdit {
		///<summary>Do Not Bill to Ins of the procedure's stored claimprocs before the first click, by ClaimProcNum; null when it was not clicked.</summary>
		private Dictionary<long,bool> _dictNoBillInsBefore;
		private bool _isNoBillInsProcBefore;

		private void NoBillIns_Keep() {
			if(_dictNoBillInsBefore!=null) {
				return;
			}
			_dictNoBillInsBefore=_listClaimProcs.Where(x => x.ClaimProcNum!=0).GroupBy(x => x.ClaimProcNum).ToDictionary(x => x.Key,x => x.First().NoBillIns);
			_isNoBillInsProcBefore=_procedure.NoBillIns;
		}

		///<summary>Cancel: the box as it was before the first click, saved as a click saves it, with its entry in the Audit Trail, and the estimates of the procedure as it is
		///stored. An estimate added or deleted in the window meanwhile stays so. The automation of the click has run already and is not taken back.</summary>
		private void NoBillIns_Restore() {
			if(_dictNoBillInsBefore==null) {
				return;
			}
			Procedure procedure=Procedures.GetOneProc(_procedure.ProcNum,false);
			List<OpenPmsDentalBusiness.ClaimProc> listClaimProcs=ClaimProcs.RefreshForProc(_procedure.ProcNum);
			bool? isNoBillInsNow=Procedures.GetNoBillInsState(listClaimProcs);
			bool isChanged=false;
			foreach(OpenPmsDentalBusiness.ClaimProc claimProc in listClaimProcs) {
				if(!claimProc.Status.In(ClaimProcStatus.Estimate,ClaimProcStatus.CapClaim,ClaimProcStatus.CapEstimate)
					|| !_dictNoBillInsBefore.TryGetValue(claimProc.ClaimProcNum,out bool isNoBillInsBefore) || claimProc.NoBillIns==isNoBillInsBefore)
				{
					continue;
				}
				claimProc.NoBillIns=isNoBillInsBefore;
				isChanged=true;
				if(IsClaimsAreaServedNow()) {
					SaveNoBillInsRouted(claimProc);
				}
				else {
					ClaimProcs.Update(claimProc);
				}
			}
			if(procedure==null || (!isChanged && procedure.NoBillIns==_isNoBillInsProcBefore)) {
				return;
			}
			Procedures.RestoreNoBillIns(procedure,_isNoBillInsProcBefore,isNoBillInsNow,Procedures.GetNoBillInsState(listClaimProcs));
			if(IsClaimsAreaServedNow()) {
				_procedure=procedure;
				_listClaimProcs=listClaimProcs;
				RecomputeAfterNoBillInsRouted();
				return;
			}
			Procedures.ComputeEstimates(procedure,_patient.PatNum,ref listClaimProcs,false,_listInsPlans,_listPatPlans,_listBenefits,
				null,null,true,
				_patient.Age,_listInsSubs,
				null,false,false,_listSubstitutionLinks,false,
				null,_lookupFees);
		}
	}
}
