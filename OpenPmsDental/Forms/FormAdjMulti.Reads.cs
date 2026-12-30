// READS-PAYMENTS, piece P4 (docs/port-notes/READS-PAYMENTS.md, section 11): Add Multiple Adjustments read through the OpenPMS API: what is left on each procedure, and, where the practice sends accounts to the
// collection agency, whether this family is with it. The window is filled by the same code either way (Fill).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormAdjMulti {
		private sealed class ReadData {
			public AccountChargeRows Charges { get; }
			///<summary>Null without the agency.</summary>
			public AdjustmentData? Family { get; }

			public ReadData(AccountChargeRows accountChargeRows,AdjustmentData? adjustmentData) {
				Charges=accountChargeRows;
				Family=adjustmentData;
			}
		}

		///<summary>Null: read from the database.</summary>
		private ApiDialog<ApiListQuestion,ReadData>? _apiDialog;

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			//The agency's own facts come with an adjustment that is not made yet.
			AdjustmentQuestion? adjustmentQuestion=_program.Enabled ? AdjustmentQuestion.OfNew(_patient.PatNum,0) : null;
			_apiDialog=new ApiDialog<ApiListQuestion,ReadData>(this,butOk.Parent!,LayoutManager,"Add Multiple Adjustments",
				(apiListQuestion,jsonObject) => new ReadData(AccountChargeRows.Read(apiListQuestion,jsonObject),adjustmentQuestion==null ? null : AdjustmentReads.Read(adjustmentQuestion)),
				() => {
					Fill();
					return true;
				},Reads_Take,Lan.g(this,"What is left on the procedures cannot be shown now."),Lan.g(this,"The patient has been deleted."));
			_apiDialog.Ask(AccountChargeRows.AskPatient(_patient.PatNum,isPlanned:false,isInsuranceOverpaid:true));
			return true;
		}

		///<summary>What is left on the procedures. What was added here stays, and so does what is chosen.</summary>
		private void Reads_Take() {
			HashSet<long> hashSetProcNums=gridMain.SelectedTags<Procedure>().Select(x => x.ProcNum).ToHashSet();
			List<Adjustment> listAdjustments=gridMain.SelectedTags<Adjustment>();
			FillGrid();
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				object? tag=gridMain.ListGridRows[i].Tag;
				if((tag is Procedure procedure && hashSetProcNums.Contains(procedure.ProcNum)) || (tag is Adjustment adjustment && listAdjustments.Contains(adjustment))) {
					gridMain.SetSelected(i);
				}
			}
		}

		///<summary>Whether one of them belongs to an ortho case.</summary>
		private bool IsAnyOrthoLinked(List<long> listProcNums) {
			return _apiDialog==null ? OrthoProcLinks.GetManyForProcs(listProcNums).Count>0 : listProcNums.Exists(_apiDialog.Data!.Charges.IsOrthoLinked);
		}

		private bool IsGuarantorInCollections() {
			return _apiDialog==null ? Patients.IsGuarCollections(_patientGuar.PatNum) : _apiDialog.Data!.Family?.IsGuarantorInCollections==true;
		}

		private long GetClinicNumGuarantor() {
			return _apiDialog==null ? _patientGuar.ClinicNum : _apiDialog.Data!.Family?.ClinicNumGuarantor??0;
		}
	}
}
