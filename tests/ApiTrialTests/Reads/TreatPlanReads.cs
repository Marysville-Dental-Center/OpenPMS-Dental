// READS-G10: the Treatment Plan module (docs/port-notes/READS-TP.md): the plans of a patient, the rows of each with their amounts, the figures of the coverage or the discount plan, the preauthorizations.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbDiscountPlan=OpenPmsDentalBusiness.DiscountPlan;
using DbDiscountPlanSub=OpenPmsDentalBusiness.DiscountPlanSub;
using DbProcedure=OpenPmsDentalBusiness.Procedure;
using DbTreatPlan=OpenPmsDentalBusiness.TreatPlan;
using DbTreatPlanAttach=OpenPmsDentalBusiness.TreatPlanAttach;

namespace ApiTrialTests.Reads {
	public static class TreatPlanReads {
		private const string TABLE=ReadResult.NAME+".";
		public const string SAVED="Edit Treatment Plan, a saved one";
		public const string CURRENT="Edit Treatment Plan, an active or inactive one";
		public const string DISCOUNT_PLAN="A patient's discount plan";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Treatment Plan, a patient as the module shows them") { Covers=new[] { "TreatmentPlanModules.GetModuleData" },Operations=new[] { ApiOperations.GetTreatPlanModule },
				Rights=new[] { EnumPermType.TPModule },Writes=new[] { EnumPermType.TPModule },IsLineEachTime=true,IsReread=true,
				Cases=x => GetPatNums(x).Select(y => new ReadCase("PatNum "+y,() => ShowDirect(y),() => ShowRouted(y)) { Rules=new ReadRules {
					Keys={ [TABLE+"Plans"]="TreatPlanNum",[TABLE+"Coverages"]="PatPlanNum",[TABLE+"PreAuths"]="ClaimNum",[TABLE+"Facts"]="Fact" } } }) };//the rows of a plan are compared by their place
			yield return new ReadTrial("ClaimProcs.RefreshForTP") { Covers=new[] { "ClaimProcs.RefreshForTP" },Operations=new[] { ApiOperations.ListClaimProcs },Rights=new[] { EnumPermType.ClaimView,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule },
				Cases=x => GetPatNums(x).Select(y => new ReadCase("PatNum "+y,() => ClaimProcs.RefreshForTP(y)) { Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME },ColumnsLeftOut=new[] { "SecurityHash" } } }) };//the server makes the hash
			yield return new ReadTrial(SAVED) { Operations=new[] { ApiOperations.GetTreatPlan },Rights=new[] { EnumPermType.TPModule,EnumPermType.ChartModule },
				Cases=x => GetPlanNums(x,TreatPlanStatus.Saved).Select(y => new ReadCase("TreatPlanNum "+y,() => ShowSaved(y),() => {
					TreatPlanEditData treatPlanEditData=TreatPlanEditData.Read(y);
					return ShowSaved(treatPlanEditData.TreatPlan,treatPlanEditData.ResponsPartyName,treatPlanEditData.Document?.Description);
				})) };
			yield return new ReadTrial(CURRENT) { Operations=new[] { ApiOperations.GetTreatPlanEdit },Rights=new[] { EnumPermType.TPModule,EnumPermType.ChartModule },
				Cases=x => GetPlanNums(x,TreatPlanStatus.Active,TreatPlanStatus.Inactive).Select(y => new ReadCase("TreatPlanNum "+y,() => ShowCurrent(GetPatNumOfPlan(x,y),y,isRouted:false),() => ShowCurrent(GetPatNumOfPlan(x,y),y,isRouted:true)) {
					Rules=new ReadRules { TablesWithoutOrder=new[] { TABLE+"Procedures" } } }) };//the window sorts them
			yield return new ReadTrial(DISCOUNT_PLAN) { Operations=new[] { ApiRowTables.Get<DbDiscountPlanSub>().Get! },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.TPModule },
				Cases=x => x.GetNums("SELECT DiscountSubNum FROM discountplansub INNER JOIN patient ON patient.PatNum=discountplansub.PatNum INNER JOIN discountplan ON discountplan.DiscountPlanNum=discountplansub.DiscountPlanNum "
						+"WHERE PatStatus NOT IN("+(int)PatientStatus.Archived+","+(int)PatientStatus.Deleted+") ORDER BY DiscountSubNum DESC LIMIT 12").Select(y => new ReadCase("DiscountSubNum "+y,() => {
					DbDiscountPlanSub discountPlanSub=DiscountPlanSubs.GetOne(y);
					return ShowDiscountPlan(discountPlanSub,DiscountPlans.GetPlan(discountPlanSub.DiscountPlanNum),Patients.GetLim(discountPlanSub.PatNum).GetNameLF());
				},() => {
					DiscountPlanSubWhole discountPlanSubWhole=DiscountPlanSubReads.Get(y);
					return ShowDiscountPlan(discountPlanSubWhole.DiscountPlanSub,discountPlanSubWhole.DiscountPlan,discountPlanSubWhole.PatientName);
				})) };
			yield return new ReadTrial("Insurance Remaining") { Operations=new[] { ApiOperations.GetPatientInsuranceSummary },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.TPModule,EnumPermType.ClaimView,EnumPermType.AccountModule },
				Cases=x => GetPatNumsInsured(x).Select(y => new ReadCase("PatNum "+y,() => ShowRemaining(Benefits.GetCoveragesLeft(y),Benefits.GetServiceLimitsLeft(y)),() => {
					InsuranceLeftData insuranceLeftData=InsuranceLeftData.Read(y);
					return ShowRemaining(insuranceLeftData.ListCoverages,insuranceLeftData.ListServiceLimits);
				}) { Rules=new ReadRules { Keys={ [TABLE+"Coverages"]="PatPlanNum" },OrderColumns={ [TABLE+"Limits"]="Category" } } }) };//two coverages with the same limit: the database's own order says nothing
		}

		///<summary>With limits by a number of services, the most paid, two coverages, a coverage of somebody else, and one without any.</summary>
		private static List<long> GetPatNumsInsured(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			Add("SELECT DISTINCT patplan.PatNum FROM patplan INNER JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum INNER JOIN benefit ON benefit.PlanNum=inssub.PlanNum OR benefit.PatPlanNum=patplan.PatPlanNum "
				+"WHERE benefit.CovCatNum!=0 AND benefit.BenefitType="+(int)InsBenefitType.Limitations+" AND benefit.QuantityQualifier="+(int)BenefitQuantity.NumberOfServices+" ORDER BY patplan.PatNum LIMIT 8");
			Add("SELECT patplan.PatNum FROM patplan INNER JOIN claimproc ON claimproc.PatNum=patplan.PatNum AND claimproc.InsSubNum=patplan.InsSubNum GROUP BY patplan.PatNum ORDER BY COUNT(*) DESC,patplan.PatNum LIMIT 8");
			Add("SELECT PatNum FROM patplan WHERE Ordinal=2 ORDER BY PatNum LIMIT 4");
			Add("SELECT DISTINCT patplan.PatNum FROM patplan INNER JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum WHERE inssub.Subscriber!=patplan.PatNum ORDER BY patplan.PatNum LIMIT 4");
			Add("SELECT PatNum FROM patient WHERE PatStatus=0 AND NOT EXISTS(SELECT 1 FROM patplan WHERE patplan.PatNum=patient.PatNum) ORDER BY PatNum LIMIT 1");
			return GetOnlyShown(readData,listPatNums);
		}

		///<summary>As the window writes it.</summary>
		private static DataSet ShowRemaining(List<CoverageLeft> listCoverages,List<ServiceLimitLeft> listServiceLimitLefts) {
			DataSet dataSet=new DataSet();
			AddCoverages(dataSet,listCoverages.Take(2));
			DataTable table=dataSet.Tables.Add("Limits");
			foreach(string column in new[] { "Carrier","Subscriber","Category","Quantity","Used","Remaining" }) {
				table.Columns.Add(column,typeof(object));
			}
			foreach(ServiceLimitLeft serviceLimitLeft in listServiceLimitLefts) {
				table.Rows.Add(serviceLimitLeft.CarrierName,serviceLimitLeft.SubscriberName,serviceLimitLeft.CategoryDescription,serviceLimitLeft.Quantity,ToShown(serviceLimitLeft.Used),ToShown(serviceLimitLeft.Remaining));
			}
			return dataSet;
		}

		#region The windows
		///<summary>The newest, and those with a responsible party, a document, a signature, and the inactive ones.</summary>
		private static List<long> GetPlanNums(ReadData readData,params TreatPlanStatus[] arrayTreatPlanStatuses) {
			string from="SELECT TreatPlanNum FROM treatplan INNER JOIN patient ON patient.PatNum=treatplan.PatNum WHERE PatStatus NOT IN("+(int)PatientStatus.Archived+","+(int)PatientStatus.Deleted+") AND TPStatus IN("
				+string.Join(",",arrayTreatPlanStatuses.Select(x => (int)x))+") ";
			List<long> listTreatPlanNums=new List<long>();
			foreach(string which in new[] { "","AND treatplan.ResponsParty>0 ","AND treatplan.DocNum>0 ","AND treatplan.Signature!='' ","AND TPStatus="+(int)TreatPlanStatus.Inactive+" " }) {
				listTreatPlanNums.AddRange(readData.GetNums(from+which+"ORDER BY TreatPlanNum DESC LIMIT 5"));
			}
			return listTreatPlanNums.Distinct().ToList();
		}

		///<summary>The module knows it.</summary>
		private static long GetPatNumOfPlan(ReadData readData,long treatPlanNum) {
			return readData.GetNums("SELECT PatNum FROM treatplan WHERE TreatPlanNum="+treatPlanNum.ToString(CultureInfo.InvariantCulture)).Single();
		}

		private static DataTable ShowSaved(long treatPlanNum) {
			DbTreatPlan treatPlan=TreatPlans.GetOne(treatPlanNum);
			return ShowSaved(treatPlan,treatPlan.ResponsParty==0 ? "" : Patients.GetLim(treatPlan.ResponsParty).GetNameLF(),treatPlan.DocNum==0 ? null : Documents.GetByNum(treatPlan.DocNum,doReturnNullIfNotFound:true)?.Description);
		}

		///<summary>As Edit Treatment Plan shows it.</summary>
		private static DataTable ShowSaved(DbTreatPlan treatPlan,string responsPartyName,string? descriptionDocument) {
			DataTable table=MakeFacts();
			AddPlan(table,treatPlan);
			table.Rows.Add("responsible party",responsPartyName);
			table.Rows.Add("document",treatPlan.DocNum+" "+(descriptionDocument??"none"));
			table.Rows.Add("signature",treatPlan.Signature+"|"+treatPlan.SigIsTopaz+"|"+treatPlan.SignatureText+"|"+ReadResult.ToText(treatPlan.DateTSigned));
			table.Rows.Add("signature of the practice",treatPlan.SignaturePractice+"|"+treatPlan.SignaturePracticeText+"|"+ReadResult.ToText(treatPlan.DateTPracticeSigned));
			return table;
		}

		private static DataTable MakeFacts() {
			DataTable table=new DataTable("Plan");
			table.Columns.Add("Fact",typeof(object));
			table.Columns.Add("Value",typeof(object));
			return table;
		}

		private static void AddPlan(DataTable table,DbTreatPlan treatPlan) {
			foreach((string fact,object value) in new (string,object)[] { ("plan",treatPlan.TreatPlanNum),("patient",treatPlan.PatNum),("status",treatPlan.TPStatus),("type",treatPlan.TPType),("heading",treatPlan.Heading),("note",treatPlan.Note),
				("date",treatPlan.DateTP),("presenter",treatPlan.UserNumPresenter),("entered by",treatPlan.SecUserNumEntry) }) {
				table.Rows.Add(fact,ReadResult.ToText(value));
			}
		}

		///<summary>The plan, and the patient's planned procedures with the plans they are on and the status of their appointments.</summary>
		private static DataSet ShowCurrent(long patNum,long treatPlanNum,bool isRouted) {
			TreatPlanCurEditData? treatPlanCurEditData=isRouted ? TreatPlanCurEditData.Read(patNum,treatPlanNum) : null;
			List<DbProcedure> listProcedures=treatPlanCurEditData?.ListProcedures??Procedures.GetProcsByStatusForPat(patNum,new[] { ProcStat.TP,ProcStat.TPi });
			List<DbTreatPlanAttach> listTreatPlanAttaches=treatPlanCurEditData?.ListTreatPlanAttaches??TreatPlanAttaches.GetAllForPatNum(patNum);
			List<DbAppointment> listAppointments=treatPlanCurEditData?.ListAppointments
				??Appointments.GetMultApts(listProcedures.SelectMany(x => new[] { x.AptNum,x.PlannedAptNum }).Distinct().Where(x => x>0).ToList());
			DataSet dataSet=new DataSet();
			DataTable tablePlan=MakeFacts();
			AddPlan(tablePlan,treatPlanCurEditData==null ? TreatPlans.GetOne(treatPlanNum) : treatPlanCurEditData.TreatPlan!);
			tablePlan.Rows.Add("plan of the unassigned",treatPlanCurEditData==null ? TreatPlans.GetUnassigned(patNum)?.TreatPlanNum??0 : treatPlanCurEditData.TreatPlanNumUnassigned);
			tablePlan.Rows.Add("has a discount plan",treatPlanCurEditData?.HasDiscountPlan??DiscountPlanSubs.HasDiscountPlan(patNum));
			dataSet.Tables.Add(tablePlan);
			DataTable table=dataSet.Tables.Add("Procedures");
			foreach(string column in new[] { "ProcNum","ProcStatus","Priority","CodeNum","ToothNum","ToothRange","Surf","ProcNumLab","ProcDate","AptStatus","PlannedAptStatus","Plans" }) {
				table.Columns.Add(column,typeof(object));
			}
			string GetStatus(long aptNum) => listAppointments.Find(x => x.AptNum==aptNum)?.AptStatus.ToString()??"";
			foreach(DbProcedure procedure in listProcedures) {
				table.Rows.Add(procedure.ProcNum,procedure.ProcStatus,procedure.Priority,procedure.CodeNum,procedure.ToothNum,procedure.ToothRange,procedure.Surf,procedure.ProcNumLab,procedure.ProcDate,GetStatus(procedure.AptNum),
					GetStatus(procedure.PlannedAptNum),string.Join(",",listTreatPlanAttaches.Where(x => x.ProcNum==procedure.ProcNum).Select(x => x.TreatPlanNum).Distinct().OrderBy(x => x)));
			}
			return dataSet;
		}

		private static DataTable ShowDiscountPlan(DbDiscountPlanSub discountPlanSub,DbDiscountPlan? discountPlan,string patientName) {
			DataTable table=MakeFacts();
			foreach((string fact,object value) in new (string,object)[] { ("subscription",discountPlanSub.DiscountSubNum),("patient",patientName),("from",discountPlanSub.DateEffective),("to",discountPlanSub.DateTerm),("note",discountPlanSub.SubNote),
				("plan",discountPlan?.Description??"gone"),("plan's note",discountPlan?.PlanNote??""),("fee schedule",discountPlan?.FeeSchedNum??0),("adjustment type",discountPlan?.DefNum??0) }) {
				table.Rows.Add(fact,ReadResult.ToText(value));
			}
			return table;
		}
		#endregion The windows

		///<summary>With the most procedures planned, the most saved plans, insurance, a discount plan, a preauthorization, a declined plan, and one without anything.</summary>
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			Add("SELECT PatNum FROM procedurelog WHERE ProcStatus="+(int)ProcStat.TP+" GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 8");
			Add("SELECT PatNum FROM treatplan WHERE TPStatus="+(int)TreatPlanStatus.Saved+" GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 4");
			Add("SELECT PatNum FROM treatplan WHERE TPStatus="+(int)TreatPlanStatus.Inactive+" GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 4");
			Add("SELECT DISTINCT patplan.PatNum FROM patplan INNER JOIN procedurelog ON procedurelog.PatNum=patplan.PatNum AND ProcStatus="+(int)ProcStat.TP+" WHERE Ordinal=2 ORDER BY patplan.PatNum LIMIT 4");
			Add("SELECT DISTINCT discountplansub.PatNum FROM discountplansub INNER JOIN procedurelog ON procedurelog.PatNum=discountplansub.PatNum AND ProcStatus="+(int)ProcStat.TP+" ORDER BY discountplansub.PatNum LIMIT 4");
			Add("SELECT PatNum FROM claim WHERE ClaimType='PreAuth' GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3");
			Add("SELECT DISTINCT PatNum FROM treatplandecline INNER JOIN treatplan ON treatplan.TreatPlanNum=treatplandecline.TreatPlanNum ORDER BY PatNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE PatStatus=0 AND NOT EXISTS(SELECT 1 FROM procedurelog WHERE procedurelog.PatNum=patient.PatNum) ORDER BY PatNum LIMIT 1");
			listPatNums=GetOnlyShown(readData,listPatNums);
			//The program puts the plans in step with the procedures when it opens the module, and stores the estimates that a procedure lacks; the API is asked for both by a save of its own
			//(synchronizeTreatPlans). That is none of the reading that is compared, so it is done before.
			listPatNums.ForEach(x => ShowDirect(x,doMakeSecLog:false));
			return listPatNums;
		}

		///<summary>Those that both ways show to the user: each once.</summary>
		internal static List<long> GetOnlyShown(ReadData readData,List<long> listPatNums) {
			HashSet<long> hashSetThere=new HashSet<long>(readData.GetNums("SELECT PatNum FROM patient"));//an old row can be of a patient who is gone
			bool isArchivedAllowed=Security.IsAuthorized(EnumPermType.ArchivedPatientSelect,true);
			HashSet<long> hashSetArchived=new HashSet<long>(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus="+(int)PatientStatus.Archived));
			//A subscription without its plan is repaired by the program while it reads, with a line each time. The API only names it.
			HashSet<long> hashSetWithoutPlan=new HashSet<long>(readData.GetNums("SELECT DISTINCT patplan.PatNum FROM patplan LEFT JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum "
				+"LEFT JOIN insplan ON insplan.PlanNum=inssub.PlanNum WHERE insplan.PlanNum IS NULL"));
			return listPatNums.Distinct().Where(x => hashSetThere.Contains(x) && (isArchivedAllowed || !hashSetArchived.Contains(x)) && !hashSetWithoutPlan.Contains(x)).ToList();
		}

		#region What the module shows
		///<summary>As ControlTreat makes it from the database.</summary>
		private static DataSet ShowDirect(long patNum,bool doMakeSecLog=true) {
			TPModuleData tpModuleData=TreatmentPlanModules.GetModuleData(patNum,doMakeSecLog);
			List<CoverageLeft> listCoverages=tpModuleData.DiscountPlanSub!=null ? new List<CoverageLeft>() : BenefitsLeft.GetCoverages(tpModuleData.Pat,tpModuleData.PatPlanList,tpModuleData.SubList,tpModuleData.InsPlanList,
				tpModuleData.BenefitList,tpModuleData.HistList,DateTime.Today);
			return Show(tpModuleData,listCoverages,BenefitsLeft.GetDiscountPlanUsed(tpModuleData.DiscountPlanSub,tpModuleData.DiscountPlan,DateTime.Today),TreatPlanDeclines.GetForPat(patNum).Keys,treatPlan => {
				if(treatPlan.TPStatus==TreatPlanStatus.Saved) {
					return TreatmentPlanModules.GetArchivedTpRows(true,true,treatPlan,tpModuleData.ListProcTPs.FindAll(x => x.TreatPlanNum==treatPlan.TreatPlanNum),tpModuleData.ListProcedures);
				}
				LoadActiveTPData loadActiveTPData=TreatmentPlanModules.GetLoadActiveTpData(tpModuleData.Pat,treatPlan.TreatPlanNum,tpModuleData.BenefitList,tpModuleData.PatPlanList,tpModuleData.InsPlanList,DateTime.Today,
					tpModuleData.SubList,PrefC.GetBool(PrefName.InsChecksFrequency),PrefC.IsTreatPlanSortByTooth,tpModuleData.ListSubstLinks);
				List<DbClaimProc> listClaimProcs=loadActiveTPData.ClaimProcList;
				return TreatmentPlanModules.GetActiveTpPlanTpRows(true,true,true,true,treatPlan,tpModuleData.Pat,DateTime.Today,loadActiveTPData,tpModuleData.InsPlanList,tpModuleData.BenefitList,tpModuleData.PatPlanList,
					tpModuleData.ListSubstLinks,tpModuleData.SubList,tpModuleData.DiscountPlanSub,tpModuleData.DiscountPlan,tpModuleData.ListProcedures,ref listClaimProcs,loadActiveTPData.HistList??tpModuleData.HistList);
			});
		}

		private static DataSet ShowRouted(long patNum) {
			TreatPlanModuleData treatPlanModuleData=TreatPlanModuleData.Read(new TreatPlanModuleQuestion(patNum,DateTime.Today),isReread:false);
			return Show(treatPlanModuleData.ModuleData,treatPlanModuleData.ListCoverages,treatPlanModuleData.DiscountPlanUsed,treatPlanModuleData.DictDeclines.Keys,treatPlan => {
				if(treatPlanModuleData.IsLeftOut(treatPlan.TreatPlanNum)) {//as the module: one more question for the plan that is selected
					treatPlanModuleData=TreatPlanModuleData.Read(new TreatPlanModuleQuestion(patNum,DateTime.Today,treatPlan.TreatPlanNum));
				}
				return treatPlan.TPStatus==TreatPlanStatus.Saved ? treatPlanModuleData.GetSavedRows(treatPlan,true,true)
					: treatPlanModuleData.GetCurrentRows(treatPlan.TreatPlanNum,PrefC.IsTreatPlanSortByTooth,true,true,true,out _);
			});
		}

		private static DataSet Show(TPModuleData tpModuleData,List<CoverageLeft> listCoverages,double? discountPlanUsed,IEnumerable<long> declined,Func<DbTreatPlan,List<TpRow>> funcGetRows) {
			DataSet dataSet=new DataSet();
			DataTable Make(string name,params string[] arrayColumns) {
				DataTable table=dataSet.Tables.Add(name);
				arrayColumns.ToList().ForEach(x => table.Columns.Add(x,typeof(object)));
				return table;
			}
			DataTable tableFacts=Make("Facts","Fact","Value");
			tableFacts.Rows.Add("patient",tpModuleData.Pat.PatNum);
			tableFacts.Rows.Add("discount plan",tpModuleData.DiscountPlan?.Description??"");
			tableFacts.Rows.Add("used of the discount plan",ReadResult.ToText(discountPlanUsed));
			HashSet<long> hashSetDeclined=declined.ToHashSet();
			DataTable tablePlans=Make("Plans","TreatPlanNum","TPStatus","TPType","DateTP","Heading","Note","IsSigned","IsDeclined");
			DataTable tableRows=Make("Rows","TreatPlanNum","RowType","Done","Priority","Tth","Surf","Code","Description","DescriptionToolTip","Prognosis","Dx","ProcAbbr","Fee","PriIns","SecIns","Discount","Pat","FeeAllowed","TaxEst",
				"CatPercUCR","ProvNum","DateTP","ClinicNum","Appt","HasSubstCode","ColorText","Bold");
			foreach(DbTreatPlan treatPlan in TreatPlans.GetInOrderShown(tpModuleData.ListTreatPlans)) {//as the module lists them, whichever way they came
				tablePlans.Rows.Add(treatPlan.TreatPlanNum,treatPlan.TPStatus,treatPlan.TPType,treatPlan.DateTP,treatPlan.Heading,treatPlan.Note,TreatPlanSigning.IsSignedByPatient(treatPlan),hashSetDeclined.Contains(treatPlan.TreatPlanNum));
				foreach(TpRow tpRow in funcGetRows(treatPlan)) {
					tableRows.Rows.Add(treatPlan.TreatPlanNum,tpRow.RowType,tpRow.Done,tpRow.Priority,tpRow.Tth,tpRow.Surf,tpRow.Code,tpRow.Description,tpRow.DescriptionToolTip,tpRow.Prognosis,tpRow.Dx,tpRow.ProcAbbr,
						ToShown(tpRow.Fee),ToShown(tpRow.PriIns),ToShown(tpRow.SecIns),ToShown(tpRow.Discount),ToShown(tpRow.Pat),ToShown(tpRow.FeeAllowed),ToShown(tpRow.TaxEst),tpRow.CatPercUCR,tpRow.ProvNum,tpRow.DateTP,tpRow.ClinicNum,tpRow.Appt,tpRow.RowType==TpRowType.TpRow && TreatmentPlanModules.HasSubstCodeForTpRow(tpRow,tpModuleData.PatPlanList,tpModuleData.SubList,tpModuleData.InsPlanList,tpModuleData.ListSubstLinks),tpRow.ColorText.ToArgb(),tpRow.Bold);
				}
			}
			AddCoverages(dataSet,listCoverages);
			DataTable tablePreAuths=Make("PreAuths","ClaimNum","ClaimStatus","DateSent","Carrier");
			foreach(DbClaim claim in tpModuleData.ClaimList.FindAll(x => x.ClaimType=="PreAuth")) {
				tablePreAuths.Rows.Add(claim.ClaimNum,claim.ClaimStatus,claim.DateSent,InsPlans.GetCarrierName(claim.PlanNum,tpModuleData.InsPlanList));
			}
			return dataSet;
		}

		internal static void AddCoverages(DataSet dataSet,IEnumerable<CoverageLeft> listCoverages) {
			DataTable table=dataSet.Tables.Add("Coverages");
			foreach(string column in new[] { "PatPlanNum","FamilyAnnualMax","FamilyDeductible","AnnualMax","Deductible","DeductibleRemaining","Remaining","Pending","Used" }) {
				table.Columns.Add(column,typeof(object));
			}
			foreach(CoverageLeft coverageLeft in listCoverages) {
				table.Rows.Add(coverageLeft.PatPlanNum,ToShown(coverageLeft.FamilyAnnualMax),ToShown(coverageLeft.FamilyDeductible),ToShown(coverageLeft.AnnualMax),
					ToShown(coverageLeft.Deductible),ToShown(coverageLeft.DeductibleRemaining),ToShown(coverageLeft.Remaining),ToShown(coverageLeft.Pending),ToShown(coverageLeft.Used));
			}
		}

		///<summary>An amount as the module writes it, in cents: the database can have a half one, and the program's own calculation 180.39999999999998.</summary>
		internal static string ToShown(decimal amount) {
			return amount.ToString("F2",CultureInfo.InvariantCulture);
		}

		internal static string ToShown(double? amount) {
			return amount==null ? "" : ToShown((decimal)amount.Value);
		}
		#endregion What the module shows
	}
}
