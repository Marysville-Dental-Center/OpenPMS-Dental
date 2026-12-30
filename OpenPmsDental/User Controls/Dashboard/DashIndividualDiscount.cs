using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Of the Treatment Plan module and the Account module: no layout of a dashboard can have it.</summary>
	public partial class DashIndividualDiscount:UserControl {
		///<summary>The subscriber for the discount plan. Can be an newly instantiated sub with no valid values if no discount plan.</summary>
		private DiscountPlanSub _discountPlanSub;
		///<summary>The discount plan for the patient. Can be an newly instantiated plan with no valid values if the patient does not have a discount plan.</summary>
		private DiscountPlan _discountPlan;
		private Patient _pat;
		///<summary>What the discount plan used was told with the module's data (_used); else it is worked out.</summary>
		private bool _isUsedTold;
		private double? _used;
		public LayoutManagerForms LayoutManager;

		public DashIndividualDiscount() {
			InitializeComponent();
		}

		public void PassLayoutManager(LayoutManagerForms layoutManager){
			LayoutManager=layoutManager;
		}

		public void RefreshData(Patient pat,SheetField sheetField) {
			_isUsedTold=false;
			_pat=pat;
			if(_pat!=null) {
				_discountPlanSub=DiscountPlanSubs.GetSubForPat(pat.PatNum);
			}
			_discountPlan=null;
			if(_discountPlanSub!=null) {
				_discountPlan=DiscountPlans.GetPlan(_discountPlanSub.DiscountPlanNum);
			}
			RefreshView();
		}

		public void RefreshView() {
			if(_isUsedTold) {
				ShowDiscountPlan(_discountPlan,_used);
				return;
			}
			RefreshDiscountPlan(_pat,_discountPlanSub,_discountPlan);
		}

		///<param name="dateAsOf">The day it is shown for; left out for today.</param>
		public void RefreshDiscountPlan(Patient pat,DiscountPlanSub discountPlanSub,DiscountPlan discountPlan,DateTime dateAsOf=default) {
			_pat=pat;
			_discountPlanSub=discountPlanSub;
			_discountPlan=discountPlan;
			ShowDiscountPlan(discountPlan,pat==null ? null : BenefitsLeft.GetDiscountPlanUsed(discountPlanSub,discountPlan,dateAsOf.Year<1880 ? DateTime.Today : dateAsOf));
		}

		///<summary>used: null for a day on which the patient has no discount plan; everything is empty then.</summary>
		public void ShowDiscountPlan(DiscountPlan discountPlan,double? used) {
			groupBoxIndDiscount.Text=Lan.g(this,"Discount Plan");
			label11.Text=Lan.g(this,"Annual Max");
			label12.Text=Lan.g(this,"Adj Used");
			label18.Text=Lan.g(this,"Adj Remaining");
			double? annualMax=used==null || discountPlan==null || discountPlan.AnnualMax==-1 ? (double?)null : discountPlan.AnnualMax;
			textMaxAdj.Text=DashIndividualInsurance.ToText(annualMax);
			textUsedAdj.Text=DashIndividualInsurance.ToText(used);
			textRemainingAdj.Text=DashIndividualInsurance.ToText(annualMax-used);
		}

		public void SetData(PatientDashboardDataEventArgs data,SheetField sheetField) {
			if(!IsNecessaryDataAvailable(data)) {
				return;
			}
			ExtractData(data);
		}

		private bool IsNecessaryDataAvailable(PatientDashboardDataEventArgs data) {
			if(data.Pat==null || data.DiscountPlan==null || data.DiscountPlanSub==null) {
				return false;
			}
			return true;
		}

		private void ExtractData(PatientDashboardDataEventArgs data) {
			_isUsedTold=data.ListCoverages!=null;
			_used=data.DiscountPlanUsed;
			_pat=data.Pat;
			_discountPlan=data.DiscountPlan;
			_discountPlanSub=data.DiscountPlanSub;
		}
	}
}
