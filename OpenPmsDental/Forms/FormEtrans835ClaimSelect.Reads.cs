// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, section 8): the claims that a claim of an ERA can be matched with, read through the OpenPMS API (getEraClaimChoices): one question for a
// patient, with the carriers and the procedures of all claims. Off in this build, where the database is read. The grids are filled by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public partial class FormEtrans835ClaimSelect {
		///<summary>Null: read from the database, or not read yet.</summary>
		private EraClaimChoicesRead? _eraClaimChoicesRead;
		///<summary>The patient whose claims are listed, for the caller: number and name. Null when the claims are read from the database.</summary>
		public Patient? PatientShown { get; private set; }

		private bool IsReadThroughApi => _hx835_Claim.Era?.QuestionOfApi!=null;

		///<summary>The claims of the patient, or of the one patient with the name in the ERA when nobody was chosen yet. False: they could not be read, which was said; what is shown stays.</summary>
		private bool Reads_Ask() {
			EraClaimChoicesRead? eraClaimChoicesRead=EraL.Wait(Lan.g(this,"Reading the claims..."),
				() => EraReads.ReadChoices(_hx835_Claim.Era.QuestionOfApi!,_hx835_Claim.ClpSegmentIndex,_patNum));
			if(eraClaimChoicesRead==null) {
				return false;
			}
			_eraClaimChoicesRead=eraClaimChoicesRead;
			_patNum=eraClaimChoicesRead.Patient?.PatNum??0;
			PatientShown=eraClaimChoicesRead.Patient;
			textPatient.Text=PatientShown?.GetNameLF()??"";
			_errorProvider.SetError(butPatFind,_patNum==0 ? Lans.g(this,"Patient not found") : "");
			return true;
		}

		private List<Claim> GetClaims() {
			return IsReadThroughApi ? _eraClaimChoicesRead?.ListClaims.ToList()??new List<Claim>() : Claims.Refresh(_patNum);
		}

		private string GetCarrierName(Claim claim) {
			return IsReadThroughApi ? _eraClaimChoicesRead!.GetCarrierName(claim.ClaimNum) : Carriers.GetName(InsPlans.RefreshOne(claim.PlanNum).CarrierNum);
		}

		private int GetOrdinal(Claim claim) {
			if(IsReadThroughApi) {
				return _eraClaimChoicesRead!.GetOrdinal(claim.ClaimNum);
			}
			_listPatPlans??=PatPlans.GetPatPlansForPat(_patNum);
			return PatPlans.GetOrdinal(claim.InsSubNum,_listPatPlans);
		}

		private List<ClaimProc> GetClaimProcs(Claim claim) {
			return IsReadThroughApi ? _eraClaimChoicesRead!.GetClaimProcs(claim.ClaimNum) : ClaimProcs.RefreshForClaim(claim.ClaimNum);
		}

		///<summary>After the claim was open in its window: the list as it is now, with the same claim selected.</summary>
		private void Reads_AfterEdit(long claimNum) {
			if(!Reads_Ask()) {
				return;
			}
			FillGridClaims();
			HighlightRows();
			int index=gridClaims.ListGridRows.FindIndex(x => ((Claim)x.Tag).ClaimNum==claimNum);
			if(index>=0) {
				gridClaims.SetAll(false);
				gridClaims.SetSelected(index,setValue:true);
				FillClaimDetails(index);
			}
		}
	}
}
