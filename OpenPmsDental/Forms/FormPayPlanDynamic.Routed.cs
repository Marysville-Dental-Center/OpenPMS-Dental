// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.16 and 4.19): Payment Plan (dynamic) through the OpenPMS API: one save of the terms and the production, which makes the first charges and, for Close Plan,
// closes the plan. The window checks and asks as before; it computes no charge to be stored.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormPayPlanDynamic {
		///<summary>The family is with the collection agency, and staff agreed that the plan suspends that.</summary>
		public bool IsSuspendConfirmed;
		///<summary>The plan's number once this window has stored it, 0 until then.</summary>
		public long PayPlanNumSaved => _dynamicPaymentPlanData.PayPlan.IsNew ? 0 : _dynamicPaymentPlanData.PayPlan.PayPlanNum;

		private bool SaveRouted(PayPlanTerms terms,bool isClosing=false) {
			PayPlan payPlan=PayPlanEdit.ApplyPayPlanTermsToDynamicPaymentPlan(_dynamicPaymentPlanData.PayPlan,terms,comboCategory.GetSelectedDefNum());
			payPlan.SheetDefNum=GetSelectedSheetDefNum();
			bool isNew=payPlan.PayPlanNum==0;
			PayPlanToSave payPlanToSave=new PayPlanToSave(payPlan,isNew ? null : _payPlanOld) {
				ListLinks=_dynamicPaymentPlanData.ListPayPlanLinks,
				IsLocked=checkProductionLock.Checked,
				IsClosing=isClosing,
				ETagShown=_eTagShown
			};
			if(isNew && IsSuspendConfirmed) {
				payPlanToSave.ListAnswered.Add(PayPlanSaves.CodeCollectionsSuspended);
			}
			if(!LedgerL.TrySave(this,() => PayPlanSaves.SaveDynamic(payPlanToSave,LedgerL.Ask))) {
				return false;
			}
			_dynamicPaymentPlanData.PayPlan=payPlan;
			_payPlanOld=payPlan.Copy();
			_eTagShown="";
			return true;
		}
	}
}
