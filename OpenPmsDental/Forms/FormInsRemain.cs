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
			gridRemainTimeUnits.BeginUpdate();
			gridRemainTimeUnits.ListGridRows.Clear();
			List<PatPlan> listPatPlans=PatPlans.Refresh(_patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.GetMany(listPatPlans.Select(x => x.InsSubNum).ToList());
			List<Benefit> listBenefits=Benefits.Refresh(listPatPlans,listInsSubs);
			if(listBenefits.IsNullOrEmpty()) {
				gridRemainTimeUnits.EndUpdate();
				return;
			}
			List<InsPlan> listInsPlans=InsPlans.GetByInsSubs(listInsSubs.Select(x => x.InsSubNum).ToList());
			List<Carrier> listCarriers=Carriers.GetCarriers(listInsPlans.Select( x => x.CarrierNum).ToList());
			//Get the LIM information for all potential subscribers.
			List<Patient> listPatientsSubscribers=Patients.GetLimForPats(listInsSubs.Select(x => x.Subscriber).ToList());
			GridRow gridRow;
			//Get the last year of completed procedures because there is no current TimePeriod for benefits that will care about older procedures.
			//A subset of these procedures will be used for each specific benefit in order to correctly represent the time units remaining.
			List<Procedure> listProceduresCompleted=Procedures.GetCompletedForDateRange(
				DateTime.Today.AddYears(-1),
				DateTime.Today,
				listPatNums:new List<long> { _patient.PatNum });
			//Get all of the claimprocs associated to the completed procedures in order to link procedures to insurance plans.
			List<ClaimProc> listClaimProcs=ClaimProcs.GetForProcs(listProceduresCompleted.Select(x => x.ProcNum).ToList());
			for(int i=0;i<listBenefits.Count;i++) {
				if(listBenefits[i].CovCatNum==0 //no category
					|| listBenefits[i].BenefitType != InsBenefitType.Limitations //benefit type is not limitations
					|| (listBenefits[i].TimePeriod != BenefitTimePeriod.CalendarYear //neither calendar year, serviceyear, or 12 months
						&& listBenefits[i].TimePeriod != BenefitTimePeriod.ServiceYear
						&& listBenefits[i].TimePeriod != BenefitTimePeriod.NumberInLast12Months)
					|| listBenefits[i].Quantity < 0//quantity is negative (negatives are allowed in FormBenefitEdit)
					|| listBenefits[i].QuantityQualifier != BenefitQuantity.NumberOfServices//qualifier us not the number of services
					|| (listBenefits[i].CoverageLevel != BenefitCoverageLevel.Family //neither individual nor family coverage level
						&& listBenefits[i].CoverageLevel != BenefitCoverageLevel.Individual)) 
				{
					continue;
				}
				List<Procedure> listProcedures;
				//for calendar year, get completed procs from January.01.CurYear ~ Curdate
				if(listBenefits[i].TimePeriod==BenefitTimePeriod.CalendarYear) {
					//01/01/CurYear. is there a better way?
					listProcedures=listProceduresCompleted.FindAll(x => x.ProcDate>=new DateTime(DateTime.Today.Year,1,1));
				}
				else if(listBenefits[i].TimePeriod==BenefitTimePeriod.NumberInLast12Months) {
					//today - 12 months - 1 day. Procedures exactly 1 year ago are not counted in the range
					listProcedures=listProceduresCompleted.FindAll(x => x.ProcDate>=DateTime.Today.AddYears(-1).AddDays(1));
				}
				else { //if not calendar year, then it must be service year
					int monthRenew=InsPlans.RefreshOne(listBenefits[i].PlanNum).MonthRenew; //monthrenew only stores the month as an int.
					if(DateTime.Today.Month >= monthRenew) {//if the the current date is past the renewal month, use the current year
						listProcedures=listProceduresCompleted.FindAll(x => x.ProcDate>=new DateTime(DateTime.Today.Year,monthRenew,1));
					}
					else { //otherwise use the previous year
						listProcedures=listProceduresCompleted.FindAll(x => x.ProcDate>=new DateTime(DateTime.Today.Year-1,monthRenew,1));
					}
				}
				Dictionary<long,List<ClaimProc>> dictionaryListClaimProcsPerSub;
				if(listBenefits[i].PatPlanNum!=0) {
					//The list of benefits that we are looping through was filled via listPatPlans so this will never fail.
					//If this line fails then it means that there was a valid PlanNum AND a valid PatPlanNum set on the benefit which is invalid ATM.
					dictionaryListClaimProcsPerSub=listClaimProcs.FindAll(x => x.InsSubNum==listPatPlans.First(y => y.PatPlanNum==listBenefits[i].PatPlanNum).InsSubNum)
						.GroupBy(x => x.InsSubNum)
						.ToDictionary(x => x.Key,x => x.ToList());
				}
				else {//benefit.PatPlanNum was not set so benefit.PlanNum must be set.
					dictionaryListClaimProcsPerSub=listClaimProcs.FindAll(x => x.PlanNum==listBenefits[i].PlanNum)
						.GroupBy(x => x.InsSubNum)
						.ToDictionary(x => x.Key,x => x.ToList());
				}
				foreach(long insSubNum in dictionaryListClaimProcsPerSub.Keys) {
					//The insSubNum should have a corresponding entry within listInsSubs.
					InsSub insSub=listInsSubs.FirstOrDefault(x => x.InsSubNum==insSubNum);
					if(insSub==null) {
						continue;//If not found then there are claimprocs associated to an inssub that is associated to a dropped or missing plan.
					}
					InsPlan insPlan=listInsPlans.FirstOrDefault(x => x.PlanNum==insSub.PlanNum);
					Carrier carrier=listCarriers.FirstOrDefault(x => x.CarrierNum==insPlan.CarrierNum);
					Patient patientSubscriber=listPatientsSubscribers.FirstOrDefault(x => x.PatNum==insSub.Subscriber);
					CovCat covCat=CovCats.GetCovCat(listBenefits[i].CovCatNum);
					//Filter out any procedures that are not associated to the insurance plan of the current benefit.
					List <Procedure> listProceduresFilter=listProcedures.FindAll(x => dictionaryListClaimProcsPerSub[insSubNum].Select(y => y.ProcNum).Contains(x.ProcNum));
					//Calculate the amount used for one benefit.
					double amtUsed=CovCats.GetAmtUsedForCat(listProceduresFilter,covCat);
					double amtRemain=listBenefits[i].Quantity-amtUsed;
					gridRow=new GridRow((carrier==null) ? "Unknown" : carrier.CarrierName,
						(patientSubscriber==null) ? "Unknown" : patientSubscriber.GetNameFL(),
						covCat.Description.ToString(),
						listBenefits[i].Quantity.ToString(),
						amtUsed.ToStringNetFx("F"),
						(amtRemain > 0) ? amtRemain.ToStringNetFx("F") : "0");
					gridRemainTimeUnits.ListGridRows.Add(gridRow);
				}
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