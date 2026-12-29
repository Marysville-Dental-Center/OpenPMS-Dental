// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md, section 9): the treatment credits of an older payment plan read through the OpenPMS API: what is left on the patient's procedures, in one answer for both
// settings of "Show implicitly paid off procedures". Off in this build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;

namespace OpenPmsDental {
	public partial class FormPayPlanCredits {
		private sealed class ReadData {
			public AccountChargeRows Charges { get; }
			///<summary>The dynamic plans among those that a procedure is on.</summary>
			public HashSet<long> PayPlanNumsDynamic { get; }

			public ReadData(AccountChargeRows accountChargeRows) {
				Charges=accountChargeRows;
				List<long> listPayPlanNums=accountChargeRows.GetProceduresOnPlans().Select(x => x.payPlanNum).Distinct().ToList();
				PayPlanNumsDynamic=listPayPlanNums.FindAll(x => accountChargeRows.IsDynamic(x)==true).ToHashSet();
				List<long> listPayPlanNumsUnknown=listPayPlanNums.FindAll(x => accountChargeRows.IsDynamic(x)==null);//of an API that doesn't tell it
				if(listPayPlanNumsUnknown.Count>0) {
					PayPlanNumsDynamic.UnionWith(ApiRows.List(new PayPlanFilter { PayPlanNums=listPayPlanNumsUnknown }).Where(x => x.IsDynamic).Select(x => x.PayPlanNum));
				}
			}
		}

		///<summary>Null: read from the database.</summary>
		private ApiDialog<ApiListQuestion,ReadData>? _apiDialog;

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi) {
				return false;
			}
			_apiDialog=new ApiDialog<ApiListQuestion,ReadData>(this,butSave.Parent!,LayoutManager,"Payment Plan Credits",(apiListQuestion,jsonObject) => new ReadData(AccountChargeRows.Read(apiListQuestion,jsonObject)),() => {
				Fill();
				return true;
			},Reads_Take,Lan.g(this,"What is left on the procedures cannot be shown now."),Lan.g(this,"The patient has been deleted."));
			_apiDialog.Ask(AccountChargeRows.AskFamily(_patient.PatNum));
			return true;
		}

		///<summary>What is left on the procedures. The credits are the window's own, and what is chosen or typed stays.</summary>
		private void Reads_Take() {
			List<PayPlanEdit.PayPlanEntry> listPayPlanEntries=gridMain.SelectedTags<PayPlanEdit.PayPlanEntry>();
			FillGrid();
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				PayPlanEdit.PayPlanEntry payPlanEntry=(PayPlanEdit.PayPlanEntry)gridMain.ListGridRows[i].Tag;
				if(listPayPlanEntries.Any(x => x.Charge==payPlanEntry.Charge && x.ProcNumOrd==payPlanEntry.ProcNumOrd)) {
					gridMain.SetSelected(i,true);
				}
			}
		}

		///<summary>The procedures among those selected that are on a dynamic plan, also one that has not charged anything for them yet: else both plans would take the procedure off the account.</summary>
		private List<long> GetProcNumsDynamicPayPlan(List<PayPlanEdit.PayPlanEntry> listPayPlanEntriesSelected) {
			List<long> listProcNums=listPayPlanEntriesSelected.Where(x => x.Proc!=null).Select(x => x.Proc.ProcNum).Distinct().ToList();
			if(_apiDialog!=null) {
				return _apiDialog.Data!.Charges.GetProceduresOnPlans().Where(x => _apiDialog.Data.PayPlanNumsDynamic.Contains(x.payPlanNum)).Select(x => x.procNum).Distinct().ToList();
			}
			return _constructResults.ListAccountEntries.Where(x => x.GetType()==typeof(FauxAccountEntry) && ((FauxAccountEntry)x).IsDynamic && x.ProcNum>0).Select(x => x.ProcNum)
				.Concat(PayPlanLinks.GetForFKeysAndLinkType(listProcNums,PayPlanLinkType.Procedure).Select(x => x.FKey)).Distinct().ToList();
		}

		///<param name="isExplicitOnly">What is left after what is attached to a procedure; false: after all credits of the family.</param>
		private PaymentEdit.ConstructResults GetConstructResults(bool isExplicitOnly) {
			if(_apiDialog==null) {
				return PaymentEdit.ConstructAndLinkChargeCredits(_patient.PatNum,isIncomeTxfr:isExplicitOnly,doIncludeTreatmentPlanned:true);
			}
			List<AccountEntry> listAccountEntries=_apiDialog.Data!.Charges.GetRows(isAll:!isExplicitOnly).ConvertAll(x => x.Entry);
			foreach(FauxAccountEntry fauxAccountEntry in listAccountEntries.OfType<FauxAccountEntry>()) {
				fauxAccountEntry.IsDynamic=_apiDialog.Data.PayPlanNumsDynamic.Contains(fauxAccountEntry.PayPlanNum);
			}
			//A procedure that is paid is listed all the same when it is on this plan, which the credits of the plan say (PayPlanEdit.CreatePayPlanEntriesForAccountCharges).
			foreach(AccountEntry accountEntry in listAccountEntries.FindAll(x => x.Tag is Procedure)) {
				listAccountEntries.AddRange(accountEntry.ListPayPlanPrincipalApplieds.Select(x => new FauxAccountEntry(new PayPlanCharge { PayPlanNum=x.PayPlanNum,PatNum=accountEntry.PatNum,ProcNum=accountEntry.ProcNum,
					ChargeType=PayPlanChargeType.Credit,Principal=(double)x.PrincipalApplied },isPrincipal:true) { AccountEntryProc=accountEntry,AmountEnd=0 }));
			}
			return new PaymentEdit.ConstructResults(_patient.PatNum,0,0,0,System.DateTime.MinValue,listAccountEntries:listAccountEntries);
		}
	}
}
