using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using CodeBase;
using System.Linq;
using System.Globalization;

namespace OpenPmsDental {
	public partial class FormInsRemain:FormODBase {

		private Patient _patient;
		private Family _family;


		public FormInsRemain(long selectedPatNum) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_family=Patients.GetFamily(selectedPatNum);
			_patient=_family.GetPatient(selectedPatNum);
		}

		private void FormInsRemain_Load(object sender,EventArgs e) {
			SetGridCols();
			FillGrid();
			FillSummary();
		}

		/// <summary>Column sizes can be changed as needed</summary>
		private void SetGridCols() { 
			GridColumn col;
			gridRemainTimeUnits.BeginUpdate();
			gridRemainTimeUnits.Columns.Clear();
			col=new GridColumn(Lan.g(gridRemainTimeUnits.TranslationName,"Carrier"),60){ IsWidthDynamic=true };
			gridRemainTimeUnits.Columns.Add(col);
			col=new GridColumn(Lan.g(gridRemainTimeUnits.TranslationName,"Subscriber"),60){ IsWidthDynamic=true };
			gridRemainTimeUnits.Columns.Add(col);
			col=new GridColumn(Lan.g(gridRemainTimeUnits.TranslationName,"Category"),60){ IsWidthDynamic=true };
			gridRemainTimeUnits.Columns.Add(col);
			col=new GridColumn(Lan.g(gridRemainTimeUnits.TranslationName,"Qty"),60,HorizontalAlignment.Center);
			gridRemainTimeUnits.Columns.Add(col);
			col=new GridColumn(Lan.g(gridRemainTimeUnits.TranslationName,"Used"),60,HorizontalAlignment.Center);
			gridRemainTimeUnits.Columns.Add(col);
			col=new GridColumn(Lan.g(gridRemainTimeUnits.TranslationName,"Remaining"),67,HorizontalAlignment.Center);
			gridRemainTimeUnits.Columns.Add(col);
			gridRemainTimeUnits.EndUpdate();
		}

		private void FillGrid() {
			ShowServiceLimits(Benefits.GetServiceLimitsLeft(_patient.PatNum));
		}

		private void ShowServiceLimits(List<ServiceLimitLeft> listServiceLimitLefts) {
			gridRemainTimeUnits.BeginUpdate();
			gridRemainTimeUnits.ListGridRows.Clear();
			for(int i=0;i<listServiceLimitLefts.Count;i++) {
				ServiceLimitLeft serviceLimitLeft=listServiceLimitLefts[i];
				gridRemainTimeUnits.ListGridRows.Add(new GridRow(serviceLimitLeft.CarrierName??"Unknown",
					serviceLimitLeft.SubscriberName??"Unknown",
					serviceLimitLeft.CategoryDescription,
					serviceLimitLeft.Quantity.ToString(),
					serviceLimitLeft.Used.ToStringNetFx("F"),
					(serviceLimitLeft.Remaining > 0) ? serviceLimitLeft.Remaining.ToStringNetFx("F") : "0"));
			}
			gridRemainTimeUnits.EndUpdate();
		}

		///<summary>The same figures as the insurance boxes of the Account and the Treatment Plan (BenefitsLeft), as of today.</summary>
		private void FillSummary() {
			List<CoverageLeft> listCoverages=new List<CoverageLeft>();
			if(_patient!=null) {
				List<PatPlan> listPatPlans=PatPlans.Refresh(_patient.PatNum);
				if(!PatPlans.IsPatPlanListValid(listPatPlans)) {
					//PatPlans had invalid references and need to be refreshed.
					listPatPlans=PatPlans.Refresh(_patient.PatNum);
				}
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(_family);
				List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
				List<Benefit> listBenefits=Benefits.Refresh(listPatPlans,listInsSubs);
				List<ClaimProcHist> listClaimProcHists=ClaimProcs.GetHistList(_patient.PatNum,listBenefits,listPatPlans,listInsPlans,DateTime.Today,listInsSubs);
				listCoverages=BenefitsLeft.GetCoverages(_patient,listPatPlans,listInsSubs,listInsPlans,listBenefits,listClaimProcHists,DateTime.Today);
			}
			ShowCoverage(listCoverages.ElementAtOrDefault(0),textFamPriMax,textFamPriDed,textPriMax,textPriDed,textPriDedRem,textPriUsed,textPriPend,textPriRem);
			ShowCoverage(listCoverages.ElementAtOrDefault(1),textFamSecMax,textFamSecDed,textSecMax,textSecDed,textSecDedRem,textSecUsed,textSecPend,textSecRem);
		}

		///<summary>Without a coverage, and where the plan has no such amount, the box stays empty.</summary>
		private static void ShowCoverage(CoverageLeft coverageLeft,TextBox textFamMax,TextBox textFamDed,TextBox textMax,TextBox textDed,TextBox textDedRem,TextBox textUsed,TextBox textPend,TextBox textRem) {
			textFamMax.Text=GetAmountText(coverageLeft?.FamilyAnnualMax);
			textFamDed.Text=GetAmountText(coverageLeft?.FamilyDeductible);
			textMax.Text=GetAmountText(coverageLeft?.AnnualMax);
			textDed.Text=GetAmountText(coverageLeft?.Deductible);
			textDedRem.Text=GetAmountText(coverageLeft?.DeductibleRemaining);
			textUsed.Text=GetAmountText(coverageLeft?.Used);
			textPend.Text=GetAmountText(coverageLeft?.Pending);
			textRem.Text=GetAmountText(coverageLeft?.Remaining);
		}

		private static string GetAmountText(double? amount) {
			return amount==null ? "" : amount.Value.ToStringNetFx("F");
		}

	}
}