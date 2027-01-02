// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, S1 and S11): the Family module's Add Insurance and the super family guarantor's insurance through the OpenPMS
// API, which makes the rows, writes the logs and does what follows from them. The windows and questions are the program's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class ControlFamily {
		private const string TEXT_DISCOUNT_REMOVED="Discount plan removed due to patient having both an insurance plan and a discount plan. "
			+"If the patient should have a discount plan, please first remove all insurance plans before adding a discount plan.";

		///<summary>The module's menu Drop of the patient's discount plan. The API clears the discounts, writes the log and makes the treatment plans insurance ones.</summary>
		private void DropDiscountRouted() {
			bool isNoteKept=!string.IsNullOrWhiteSpace(_discountPlanSub.SubNote) && MsgBox.Show(MsgBoxButtons.YesNo,Lan.g("Commlogs","Save Subscriber Note to Commlog?"));
			using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<DiscountPlanSub>(_discountPlanSub).Begin();
			if(!InsuranceL.TrySave(() => DiscountPlanCalls.DropSub(_discountPlanSub.DiscountSubNum,isNoteKept))) {
				return;
			}
			_discountPlanSub=null;
			FillInsData();
		}

		///<summary>The patient has a discount plan and insurance. The API drops the discount plan itself when it adds insurance, so this finds one from before that. It is
		///tried while the module is read: with the API away the patient is shown all the same, and it is tried again the next time.</summary>
		private bool DropDiscountForInsuranceRouted() {
			if(!OpenPmsDentalBusiness.Api.SetupLists.SetupListRefusal.TrySave(() => DiscountPlanSubs.DropForInsurance(_discountPlanSub),out _)) {
				return false;
			}
			MsgBox.Show(TEXT_DISCOUNT_REMOVED);
			return true;
		}

		///<summary>Covers the module's patient and opens Edit Insurance Plan on it. insSubNum: the subscription picked, 0 for a new plan. A cancelled window takes the
		///new insurance back.</summary>
		private void AddInsuranceRouted(long subscriber,long insSubNum) {
			InsuranceAdded? insuranceAdded=null;
			if(!InsuranceL.TrySave(() => insuranceAdded=InsPlanEditCalls.Add(new object(),_patient.PatNum,subscriber,insSubNum))) {
				return;
			}
			using FormInsPlan formInsPlan=new FormInsPlan(insuranceAdded!.InsPlan,insuranceAdded.PatPlan,insuranceAdded.InsSub);
			formInsPlan.IsNewPlan=insSubNum==0;
			formInsPlan.IsNewPatPlan=true;
			formInsPlan.ShowDialog();
			ModuleSelected(_patient.PatNum);
		}

		///<summary>The super family guarantor's primary insurance for the family of guarNum, whose user said yes to it. A member without a member ID gets Edit Insurance
		///Plan to enter one; cancelled, that member's new coverage goes again.</summary>
		private void AddSuperGuarPriInsRouted(long guarNum) {
			List<long> listPatPlanNums=new List<long>();
			if(!InsuranceL.TrySave(() => listPatPlanNums=CoverageCalls.AddSuperFamilyInsurance(guarNum))) {
				return;
			}
			foreach(long patPlanNum in listPatPlanNums) {
				PatPlan? patPlan=PatPlans.GetByPatPlanNum(patPlanNum);
				InsSub? insSub=patPlan==null ? null : InsSubs.GetOne(patPlan.InsSubNum);
				InsPlan? insPlan=insSub==null ? null : InsPlans.GetPlan(insSub.PlanNum,null);
				if(insPlan==null) {
					continue;//dropped meanwhile
				}
				MessageBox.Show(this,Lan.g(this,"Enter the SubscriberID for")+" "+Patients.GetLim(patPlan!.PatNum).GetNameFL()+".");
				using FormInsPlan formInsPlan=new FormInsPlan(insPlan,patPlan,insSub);
				formInsPlan.IsNewPlan=false;
				formInsPlan.IsNewPatPlan=true;
				formInsPlan.IsCoverageLogged=true;
				formInsPlan.ShowDialog();
			}
		}
	}
}
