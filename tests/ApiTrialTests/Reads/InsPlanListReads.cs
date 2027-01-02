// READS-G10: the lists of insurance plans and carriers, the change logs of a plan and of a coverage, and what is read before plans are combined or hidden (docs/port-notes/READS-INS.md, sections 3 and 4).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbBenefit=OpenPmsDentalBusiness.Benefit;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;

namespace ApiTrialTests.Reads {
	public static class InsPlanListReads {
		///<summary>What Check Insurance Plan Fees takes from its rows.</summary>
		private static readonly string[] _arrayColumnsOfFeeCheck={ "PlanNum","GroupName","GroupNum","CopayFeeSched","EmpName","CarrierName","EmployerNum","CarrierNum","FeeSchedName","PlanType","IsBlueBookEnabled","FeeSched" };
		private static readonly EnumPermType[] _arrayRights={ EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule };
		private static readonly EnumPermType[] _arrayRightsPlans=_arrayRights.Concat(new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.InsuranceVerification }).ToArray();

		public static IEnumerable<ReadTrial> Get() {
			ApiOperation[] arrayPlansShown={ ApiOperations.ListInsPlansShown };
			yield return new ReadTrial("Lists, Insurance Plans") { Covers=new[] { "InsPlans.GetBigList" },Operations=arrayPlansShown,Cases=GetPlanCases };
			yield return new ReadTrial("The plans with a procedure code's overrides") { Operations=arrayPlansShown,Cases=x => x.GetNums("(SELECT FKey FROM insplanpreference WHERE FKeyType="
				+(int)InsPlanPrefFKeyType.ProcCodeNoBillIns+" GROUP BY FKey ORDER BY COUNT(*) DESC,FKey LIMIT 2) UNION SELECT MIN(CodeNum) FROM procedurecode").Select(y => new ReadCase("CodeNum "+y,() => InsPlans.GetBigList(false,"","","","","","",true,true,y)) { Rules=MakeRules("PlanNum") }) };
			yield return new ReadTrial("Check Insurance Plan Fees") { Covers=new[] { "InsPlans.GetListFeeCheck" },Operations=arrayPlansShown,Cases=GetFeeCases };
			yield return new ReadTrial("Lists, Carriers") { Covers=new[] { "Carriers.GetBigList" },Operations=new[] { ApiOperations.ListCarriersShown },Cases=GetCarrierCases };
			yield return new ReadTrial("The changes of an insurance plan") { Operations=new[] { ApiOperations.ListInsPlanChanges },Rights=_arrayRights,Cases=GetPlanChangeCases };
			yield return new ReadTrial("The changes of a coverage") { Operations=new[] { ApiOperations.ListPatPlanChanges },Rights=_arrayRights,Cases=GetPatPlanChangeCases };
			yield return new ReadTrial("InsPlans.UnusedGetCount") { Covers=new[] { "InsPlans.UnusedGetCount" },Operations=new[] { ApiOperations.CountUnusedInsPlans },Rights=new[] { EnumPermType.InsPlanEdit },
				Cases=x => new[] { new ReadCase("all plans",() => InsPlans.UnusedGetCount()) } };
			yield return new ReadTrial("InsuranceLists.GetPlans") { Covers=new[] { "InsuranceLists.GetPlans" },Operations=new[] { ApiRowTables.Get<DbInsPlan>().List! },Rights=_arrayRightsPlans,
				Cases=x => GetTogether(x).Select(y => new ReadCase("PlanNums "+string.Join(",",y),() => InsuranceLists.GetPlans(y.ToList()))) };
			yield return new ReadTrial("InsPlanMergeMismatches.GetPlanLevelBenefits") { Covers=new[] { "InsPlanMergeMismatches.GetPlanLevelBenefits" },Operations=new[] { ApiRowTables.Get<DbBenefit>().List! },
				Rights=_arrayRightsPlans,Cases=x => GetTogether(x).Select(y => new ReadCase("PlanNums "+string.Join(",",y),() => InsPlanMergeMismatches.GetPlanLevelBenefits(y.ToList())) {
					Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } }) };//compared by their kind, whatever their order
		}

		private static ReadRules MakeRules(string key) => new ReadRules { Keys={ [ReadResult.NAME]=key } };

		#region The lists
		///<summary>As the window opens, all of them, and by each box: a part of a name, a number or a group that is there, in the other case of letters.</summary>
		private static IEnumerable<ReadCase> GetPlanCases(ReadData readData) {
			ReadCase Make(string name,bool byEmployer=false,string empName="",string carrierName="",string groupName="",string groupNum="",string planNum="",string trojanID="",bool showHidden=false,bool isIncludeAll=true) =>
				new ReadCase(name,() => InsPlans.GetBigList(byEmployer,empName,carrierName,groupName,groupNum,planNum,trojanID,showHidden,isIncludeAll)) { Rules=MakeRules("PlanNum") };
			yield return Make("the first ones by employer",byEmployer:true,isIncludeAll:false);
			yield return Make("the first ones by carrier",isIncludeAll:false);
			yield return Make("all by employer, with the hidden ones",byEmployer:true,showHidden:true);
			yield return Make("all by carrier");
			foreach(long planNum in readData.GetNums("(SELECT PlanNum FROM insplan WHERE EmployerNum!=0 AND GroupNum!='' AND GroupName!='' ORDER BY PlanNum LIMIT 1) UNION (SELECT PlanNum FROM insplan ORDER BY PlanNum DESC LIMIT 1)")) {
				DbInsPlan insPlan=InsPlans.GetPlan(planNum,null);
				string Part(string text) => text.Trim().ToLowerInvariant().Substring(0,Math.Min(text.Trim().Length,4)).Trim();
				yield return Make("PlanNum "+planNum+", by the carrier",carrierName:Part(Carriers.GetName(insPlan.CarrierNum)),showHidden:true);
				yield return Make("PlanNum "+planNum+", by the employer",byEmployer:true,empName:Part(Employers.GetName(insPlan.EmployerNum)));
				yield return Make("PlanNum "+planNum+", by the group",groupName:Part(insPlan.GroupName),groupNum:Part(insPlan.GroupNum));
				yield return Make("PlanNum "+planNum+", by its number",planNum:planNum.ToString(),showHidden:true);
			}
			yield return Make("nothing found",carrierName:"no such carrier 1234");
			yield return Make("a sign that stands for any text",carrierName:"a%e");
		}

		private static IEnumerable<ReadCase> GetFeeCases(ReadData readData) {
			ReadCase Make(string name,FeeScheduleType feeScheduleType,string carrierName="",string carrierNameNot="",long feeSchedWithout=0,long feeSchedWith=0,string planType="none") => new ReadCase(name,() => {
				using DataView dataView=new DataView(InsPlans.GetListFeeCheck(carrierName,carrierNameNot,feeSchedWithout,feeSchedWith,feeScheduleType,planType));
				return ToTexts(dataView.ToTable(false,_arrayColumnsOfFeeCheck));
			}) { Rules=MakeRules("PlanNum") };
			foreach(FeeScheduleType feeScheduleType in Enum.GetValues<FeeScheduleType>()) {
				yield return Make(feeScheduleType+", all",feeScheduleType);
			}
			foreach(long feeSchedNum in readData.GetNums("SELECT FeeSched FROM insplan WHERE FeeSched!=0 GROUP BY FeeSched ORDER BY COUNT(*) DESC,FeeSched LIMIT 1")) {
				yield return Make("FeeSchedNum "+feeSchedNum,FeeScheduleType.Normal,feeSchedWith:feeSchedNum);
				yield return Make("without FeeSchedNum "+feeSchedNum,FeeScheduleType.Normal,feeSchedWithout:feeSchedNum);
			}
			yield return Make("PPO",FeeScheduleType.Normal,planType:"p");
			yield return Make("category percentage",FeeScheduleType.Normal,planType:"");
			yield return Make("with and without a part of a name",FeeScheduleType.Normal,carrierName:"a",carrierNameNot:"e");
		}

		///<summary>The window reads each as a text; a schedule that is none is 0, or nothing after a join that found none.</summary>
		private static DataTable ToTexts(DataTable table) {
			DataTable tableTexts=new DataTable();
			foreach(string name in _arrayColumnsOfFeeCheck) {
				tableTexts.Columns.Add(name);
			}
			foreach(DataRow dataRow in table.Rows) {
				tableTexts.Rows.Add(_arrayColumnsOfFeeCheck.Select(x => (object)(dataRow[x] is bool value ? (value ? "1" : "0") : dataRow[x].ToString()!)).ToArray());
			}
			return tableTexts;
		}

		private static IEnumerable<ReadCase> GetCarrierCases(ReadData readData) {
			ReadCase Make(string name,bool isCanadian=false,bool showHidden=false,string carrierName="",string phone="",string electID="") => new ReadCase(name,
				() => Carriers.GetBigList(isCanadian,showHidden,carrierName,phone,electID)) { Rules=MakeRules("CarrierNum") };
			yield return Make("all");
			yield return Make("all, with the hidden ones",showHidden:true);
			yield return Make("CDAnet",isCanadian:true);
			foreach(long carrierNum in readData.GetNums("SELECT CarrierNum FROM carrier WHERE Phone!='' AND ElectID!='' ORDER BY CarrierNum LIMIT 1")) {
				Carrier carrier=Carriers.GetCarrier(carrierNum);
				yield return Make("CarrierNum "+carrierNum+", by its phone",showHidden:true,phone:carrier.Phone);
				yield return Make("CarrierNum "+carrierNum+", by its electronic ID",showHidden:true,electID:carrier.ElectID.ToLowerInvariant());
			}
			yield return Make("a part of a name",carrierName:"DE");
			yield return Make("nothing found",carrierName:"no such carrier 1234");
		}
		#endregion The lists

		#region The change logs
		///<summary>With the most changes of its own and of its benefits, one that was verified, and one without any. Until yesterday: the trial makes some today.</summary>
		private static IEnumerable<ReadCase> GetPlanChangeCases(ReadData readData) {
			DateTime dateTo=readData.Now.Date.AddDays(-1);
			List<long> listPlanNums=readData.GetNums("SELECT PlanNum FROM insplan INNER JOIN inseditlog ON LogType="+(int)InsEditLogType.InsPlan+" AND FKey=PlanNum GROUP BY PlanNum ORDER BY COUNT(*) DESC,PlanNum LIMIT 2")
				.Concat(readData.GetNums("SELECT PlanNum FROM insplan INNER JOIN inseditlog ON LogType="+(int)InsEditLogType.Benefit+" AND ParentKey=PlanNum GROUP BY PlanNum ORDER BY COUNT(*) DESC,PlanNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT PlanNum FROM insplan WHERE PlanNum IN (SELECT FKey FROM insverifyhist WHERE VerifyType="+(int)VerifyTypes.InsuranceBenefit+") ORDER BY PlanNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT MIN(PlanNum) FROM insplan")).Distinct().ToList();
			return listPlanNums.Select(planNum => new ReadCase("PlanNum "+planNum,() => {
				DbInsPlan insPlan=InsPlans.GetPlan(planNum,null);
				return Show(InsEditLogs.GetLogsForPlan(planNum,insPlan.CarrierNum,insPlan.EmployerNum),dateTo);
			},() => Show(InsuranceLists.ReadPlanChanges(InsuranceLists.ReadNow(InsuranceLists.AskPlanChanges(planNum,DateTime.MinValue,dateTo))),dateTo)) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]="Num,DateTStamp" },OrderColumns={ [ReadResult.NAME]="DateTStamp,LogType,FKey" } } });
		}

		private static IEnumerable<ReadCase> GetPatPlanChangeCases(ReadData readData) {
			DateTime dateTo=readData.Now.Date.AddDays(-1);
			List<long> listPatPlanNums=readData.GetNums("SELECT PatPlanNum FROM patplan INNER JOIN inseditpatlog ON LogType="+(int)InsEditPatLogType.PatPlan+" AND FKey=PatPlanNum GROUP BY PatPlanNum ORDER BY COUNT(*) DESC,PatPlanNum LIMIT 2")
				.Concat(readData.GetNums("SELECT PatPlanNum FROM patplan INNER JOIN inseditpatlog ON LogType="+(int)InsEditPatLogType.Adjustment+" AND ParentKey=InsSubNum GROUP BY PatPlanNum ORDER BY COUNT(*) DESC,PatPlanNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT PatPlanNum FROM patplan WHERE PatPlanNum IN (SELECT FKey FROM insverifyhist WHERE VerifyType="+(int)VerifyTypes.PatientEnrollment+") ORDER BY PatPlanNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT MIN(PatPlanNum) FROM patplan")).Distinct().ToList();
			return listPatPlanNums.Select(patPlanNum => new ReadCase("PatPlanNum "+patPlanNum,
				() => Show(InsEditPatLogs.GetLogsForPatPlan(patPlanNum,readData.GetNums("SELECT InsSubNum FROM patplan WHERE PatPlanNum="+patPlanNum).Single()),dateTo),
				() => Show(InsuranceLists.ReadPatPlanChanges(InsuranceLists.ReadNow(InsuranceLists.AskPatPlanChanges(patPlanNum,DateTime.MinValue,dateTo))),dateTo)) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="Num,DateTStamp" },OrderColumns={ [ReadResult.NAME]="DateTStamp,LogType,FKey,FieldName" } } });
		}

		///<summary>What the windows show of a change, however long the values are.</summary>
		private static DataTable MakeTable() {
			DataTable table=new DataTable();
			foreach(string name in new[] { "Num","DateTStamp","UserNum","LogType","FKey","ParentKey","Description","FieldName","OldValue","NewValue" }) {
				table.Columns.Add(name);
			}
			return table;
		}

		private static DataTable Show(List<InsEditLog> listInsEditLogs,DateTime dateTo) {
			DataTable table=MakeTable();
			foreach(InsEditLog insEditLog in listInsEditLogs.Where(x => x.DateTStamp.Date<=dateTo)) {
				table.Rows.Add(insEditLog.InsEditLogNum,insEditLog.DateTStamp.ToString("s"),insEditLog.UserNum,insEditLog.LogType,insEditLog.FKey,insEditLog.ParentKey,insEditLog.Description,insEditLog.FieldName,
					InsEditLogBigValues.GetOldValue(insEditLog),InsEditLogBigValues.GetNewValue(insEditLog));
			}
			return table;
		}

		private static DataTable Show(List<InsEditPatLog> listInsEditPatLogs,DateTime dateTo) {
			DataTable table=MakeTable();
			foreach(InsEditPatLog insEditPatLog in listInsEditPatLogs.Where(x => x.DateTStamp.Date<=dateTo)) {
				table.Rows.Add(insEditPatLog.InsEditPatLogNum,insEditPatLog.DateTStamp.ToString("s"),insEditPatLog.UserNum,insEditPatLog.LogType,insEditPatLog.FKey,insEditPatLog.ParentKey,insEditPatLog.Description,
					insEditPatLog.FieldName,InsEditLogBigValues.GetOldValue(insEditPatLog),InsEditLogBigValues.GetNewValue(insEditPatLog));
			}
			return table;
		}
		#endregion The change logs

		///<summary>Plans that somebody could combine: three of the carrier with the most plans, the last first, and the two with the most benefits.</summary>
		private static List<List<long>> GetTogether(ReadData readData) {
			return new List<List<long>> {
				readData.GetNums("SELECT PlanNum FROM insplan WHERE CarrierNum=(SELECT CarrierNum FROM insplan GROUP BY CarrierNum ORDER BY COUNT(*) DESC,CarrierNum LIMIT 1) ORDER BY PlanNum DESC LIMIT 3"),
				readData.GetNums("SELECT insplan.PlanNum FROM insplan INNER JOIN benefit ON benefit.PlanNum=insplan.PlanNum GROUP BY insplan.PlanNum ORDER BY COUNT(*) DESC,insplan.PlanNum LIMIT 2"),
			}.Where(x => x.Count>0).ToList();
		}
	}
}
