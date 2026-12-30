// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 10): what the patient dashboard shows of a patient, read once for all of its boxes and only as much as the layout has a field for. It is read on
// the dashboard's refresh thread; a box that is made later takes it from here and asks nothing itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public sealed class DashboardFacts {
		public const string TOOTH_CHART="toothChart";
		public const string INDIVIDUAL_INSURANCE="individualInsurance";
		public const string FAMILY_INSURANCE="familyInsurance";
		///<summary>Null: nobody is chosen, or an archived patient whom the user may not choose. Then every box is empty.</summary>
		public Patient? Patient { get; private set; }
		public Family? Family { get; private set; }
		///<summary>For the words in the texts. Null without a patient.</summary>
		public StaticTextData? StaticTextData { get; private set; }
		///<summary>Of the first and the second coverage.</summary>
		public List<CoverageLeft> ListCoverages { get; private set; }=new List<CoverageLeft>();
		public List<ApptOther> ListApptOthers { get; private set; }=new List<ApptOther>();
		public List<Appointment> ListPlannedAppts { get; private set; }=new List<Appointment>();
		///<summary>Null: the patient has no active plan, and nothing that is planned is drawn.</summary>
		public TreatPlan? TreatPlanActive { get; private set; }
		///<summary>Null when the layout has no tooth chart, and without a patient.</summary>
		public ToothChartFacts? ToothChart { get; private set; }
		///<summary>With ToothChart: for the colors by provider.</summary>
		public List<Appointment> ListApptsToday { get; private set; }=new List<Appointment>();

		private DashboardFacts() {
		}

		public static DashboardFacts Read(Patient? patient,SheetDef sheetDef) {
			Meth.NoCheckMiddleTierRole();
			DashboardFacts dashboardFacts=new DashboardFacts { Patient=patient };
			if(patient==null) {
				return dashboardFacts;
			}
			bool HasSpecial(string name) => sheetDef.SheetFieldDefs.Exists(x => x.FieldType==SheetFieldType.Special && x.FieldName==name);
			bool hasToothChart=HasSpecial(TOOTH_CHART);
			bool hasCoverages=HasSpecial(INDIVIDUAL_INSURANCE) || HasSpecial(FAMILY_INSURANCE);
			List<EnumStaticTextField> listEnumStaticTextFields=sheetDef.SheetFieldDefs.Where(x => x.FieldType==SheetFieldType.StaticText).SelectMany(x => SheetFiller.GetStaticTextFields(x.FieldValue??"")).ToList();
			StaticTextFieldDependency staticTextFieldDependency=StaticTextData.GetStaticTextDependencies(listEnumStaticTextFields);
			if(hasCoverages) {
				staticTextFieldDependency|=StaticTextFieldDependency.ListPatPlans|StaticTextFieldDependency.ListInsSubs|StaticTextFieldDependency.ListInsPlans|StaticTextFieldDependency.ListBenefits
					|StaticTextFieldDependency.HistList;
			}
			if(hasToothChart) {
				staticTextFieldDependency|=StaticTextFieldDependency.ListProceduresPat;
			}
			dashboardFacts.Family=Patients.GetFamily(patient.PatNum);
			StaticTextData staticTextData=StaticTextData.GetStaticTextData(staticTextFieldDependency,patient,dashboardFacts.Family,
				SheetFiller.GetListProcCodeNumsForStaticText(out _,out _,out _,out _,out _,out _));
			dashboardFacts.StaticTextData=staticTextData;
			if(hasCoverages) {
				dashboardFacts.ListCoverages=BenefitsLeft.GetCoverages(patient,staticTextData.ListPatPlans,staticTextData.ListInsSubs,staticTextData.ListInsPlans,staticTextData.ListBenefits,
					staticTextData.HistList,DateTime.Today);
			}
			if(sheetDef.SheetFieldDefs.Exists(x => x.FieldType==SheetFieldType.Grid)) {
				dashboardFacts.ListApptOthers=Appointments.GetApptOthersForPat(patient.PatNum);
				dashboardFacts.ListPlannedAppts=Appointments.GetRefreshedPlannedAppts(patient.PatNum);
			}
			if(hasToothChart) {
				dashboardFacts.TreatPlanActive=TreatPlans.GetActiveForPat(patient.PatNum);
				dashboardFacts.ListApptsToday=Appointments.GetTodaysApptsForPat(patient.PatNum);
				dashboardFacts.ToothChart=new ToothChartFacts(staticTextData.ListProceduresPat,ProcLingualClassVs.GetForPat(patient.PatNum),ToothInitials.GetPatientData(patient.PatNum),
					OrthoHardwares.GetPatientData(patient.PatNum));
			}
			return dashboardFacts;
		}
	}
}
