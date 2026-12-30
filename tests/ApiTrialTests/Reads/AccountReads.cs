// READS-G10: the Account module (docs/port-notes/READS-RD6.md, part 1): the entries of a patient or a family with their words and balances, the payment plans, the communication log, the figures at the right, and the
// service date view, which is a part of the same answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace ApiTrialTests.Reads {
	public static class AccountReads {
		public const string ACCOUNT="Account, a patient as the module shows them";
		public const string SERVICE_DATES="Service Date View";
		private const string TABLE=ReadResult.NAME+".";
		private static readonly string[] _arrayAging=new[] { nameof(Patient.Bal_0_30),nameof(Patient.Bal_31_60),nameof(Patient.Bal_61_90),nameof(Patient.BalOver90),nameof(Patient.BalTotal),nameof(Patient.InsEst) };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(ACCOUNT) { Operations=new[] { ApiOperations.GetAccountModule },Rights=new[] { EnumPermType.AccountModule },Writes=new[] { EnumPermType.AccountModule },IsLineEachTime=true,
				Cases=GetCases };
			yield return new ReadTrial(SERVICE_DATES) { Operations=new[] { ApiOperations.GetAccountModule },Rights=new[] { EnumPermType.AccountModule },Writes=new[] { EnumPermType.AccountModule },IsLineEachTime=true,
				Cases=x => GetPatNums(x).Take(12).SelectMany(y => new[] { false,true }.Select(z => MakeServiceDates(y,z,isDetailed:!z))) };
		}

		///<summary>The account is opened first, with its line in the Audit Trail. The window then asks for this part alone, and has no line of its own.</summary>
		private static ReadCase MakeServiceDates(long patNum,bool isFamily,bool isDetailed) {
			return new ReadCase("PatNum "+patNum+(isFamily ? ", the family" : "")+(isDetailed ? ", detailed" : ""),() => {
				SecurityLogs.MakeLogEntry(EnumPermType.AccountModule,patNum,"");
				DataSet dataSet=new DataSet();
				AddServiceDates(dataSet,RpServiceDateView.GetRows(isFamily ? Patients.GetLim(patNum).Guarantor : patNum,isFamily,new ServiceDateViewOptions { IsDetailed=isDetailed }));
				return dataSet;
			},() => {
				AccountModuleReads.Read(new AccountModuleQuestion(patNum,isFamily));
				ServiceDateViewQuestion serviceDateViewQuestion=new ServiceDateViewQuestion(patNum,isFamily);
				DataSet dataSet=new DataSet();
				AddServiceDates(dataSet,serviceDateViewQuestion.Read(AppointmentWindowReads.Ask(serviceDateViewQuestion)).GetServiceDateRows(isDetailed));
				return dataSet;
			});
		}

		///<summary>Each patient alone; the largest families together, with what was paid on each procedure; and one from a day in the middle on, with a balance forward.</summary>
		private static IEnumerable<ReadCase> GetCases(ReadData readData) {
			ReadCase Make(string name,long patNum,bool isFamily,bool isWithBreakdown,DateTime dateFrom) {
				return new ReadCase("PatNum "+patNum+name,() => ShowDirect(patNum,isFamily,isWithBreakdown,dateFrom),() => ShowRouted(patNum,isFamily,isWithBreakdown,dateFrom)) { Rules=new ReadRules {
					Keys={ [TABLE+"Facts"]="Fact",[TABLE+"Coverages"]="PatPlanNum",[TABLE+"HiddenSplits"]="SplitNum",[TABLE+"RepeatCharges"]="RepeatChargeNum",[TABLE+"PatFields"]="PatFieldNum" },
					OrderColumns={ [TABLE+"RepeatCharges"]="DateStart" },
					TablesWithoutOrder=new[] { TABLE+"HiddenSplits",TABLE+"PatFields" } },IsOpenedTwice=true };//a split and a field are found by their number and name
			}
			List<long> listPatNums=GetPatNums(readData);
			List<long> listGuarantors=TreatPlanReads.GetOnlyShown(readData,readData.GetNums("SELECT patient.Guarantor FROM patient INNER JOIN procedurelog ON procedurelog.PatNum=patient.PatNum AND ProcStatus="+(int)ProcStat.C
				+" GROUP BY patient.Guarantor HAVING COUNT(DISTINCT patient.PatNum)>1 ORDER BY COUNT(*) DESC,patient.Guarantor LIMIT 6"));
			//What the program does when it opens the account is none of the reading that is compared: it stores the family's aging, and a row for the notes of who has none.
			foreach(long patNum in listPatNums.Union(listGuarantors)) {
				AccountModules.GetAll(patNum,DateTime.MinValue,DateTime.MaxValue,false,false,true,true,false,PrefC.GetBool(PrefName.OrthoEnabled));
			}
			foreach(long patNum in listPatNums) {
				yield return Make("",patNum,false,false,DateTime.MinValue);
			}
			foreach(long patNum in listGuarantors) {
				yield return Make(", the family, with what was paid on each",patNum,true,true,DateTime.MinValue);
			}
			foreach(long patNum in listPatNums.Take(3)) {
				DateTime date=readData.GetDates("SELECT ProcDate FROM procedurelog WHERE ProcStatus="+(int)ProcStat.C+" AND PatNum="+patNum+" GROUP BY ProcDate ORDER BY ProcDate DESC LIMIT 2").LastOrDefault();
				if(date.Year>1880) {
					yield return Make(", from "+date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),patNum,false,false,date);
				}
			}
		}

		///<summary>With the most of each thing that an account has, and one without any.</summary>
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			foreach(string table in new[] { "procedurelog","claim","payplan","adjustment","paysplit","statement","repeatcharge","commlog","patfield","discountplansub","installmentplan" }) {
				Add("SELECT PatNum FROM "+table+" WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3");
			}
			Add("SELECT PatNum FROM claimproc WHERE Status="+(int)ClaimProcStatus.Supplemental+" GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2");
			Add("SELECT PatNum FROM paysplit WHERE UnearnedType>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3");
			Add("SELECT PatNum FROM patplan WHERE Ordinal=2 ORDER BY PatNum LIMIT 2");
			Add("SELECT payplan.Guarantor FROM payplan INNER JOIN patient ON patient.PatNum=payplan.PatNum WHERE payplan.Guarantor!=patient.Guarantor ORDER BY payplan.PayPlanNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE PatStatus=0 AND NOT EXISTS(SELECT 1 FROM procedurelog WHERE procedurelog.PatNum=patient.PatNum) ORDER BY PatNum LIMIT 1");
			return TreatPlanReads.GetOnlyShown(readData,listPatNums);
		}

		#region What the module shows
		///<summary>As ControlAccount makes it from the database. The aging runs after it shows, so here it is that of the moment before (GetCases).</summary>
		private static DataSet ShowDirect(long patNum,bool isFamily,bool isWithBreakdown,DateTime dateFrom) {
			AccountModules.LoadData loadData=AccountModules.GetAll(patNum,dateFrom,DateTime.MaxValue,isFamily,isWithBreakdown,true,true,true,PrefC.GetBool(PrefName.OrthoEnabled),isAgingDeferred:true);
			Patient patient=loadData.Fam.GetPatient(patNum);
			List<CoverageLeft> listCoverages=BenefitsLeft.GetCoverages(patient,loadData.ListPatPlans,loadData.ListInsSubs,loadData.ListInsPlans,loadData.ListBenefits,loadData.HistList,DateTime.Today);
			List<long> listPayPlanNums=loadData.DataSetMain.Tables["payplan"]!.Select().Select(x => PIn.Long(x["PayPlanNum"].ToString())).ToList();
			ServiceDateViewOptions serviceDateViewOptions=new ServiceDateViewOptions { IsDetailed=true,DateFrom=dateFrom,DateTo=DateTime.MaxValue };
			return Show(loadData,listCoverages,ClaimProcs.GetClaimProcEstimatesForPatients(loadData.Fam.ListPats.Select(x => x.PatNum).ToList()),PayPlans.GetOverChargedPayPlans(listPayPlanNums),
				AccountModules.GetProceduresNotComplete(loadData.DataSetMain.Tables["account"]),RpServiceDateView.GetRows(isFamily ? patient.Guarantor : patNum,isFamily,serviceDateViewOptions));
		}

		private static DataSet ShowRouted(long patNum,bool isFamily,bool isWithBreakdown,DateTime dateFrom) {
			AccountModuleParts accountModuleParts=AccountModuleParts.CommLog | AccountModuleParts.Insurance | AccountModuleParts.HiddenSplits | AccountModuleParts.PatFields | AccountModuleParts.ServiceDateView;
			if(isWithBreakdown) {
				accountModuleParts|=AccountModuleParts.Breakdown;
			}
			if(PrefC.GetBool(PrefName.OrthoEnabled)) {
				accountModuleParts|=AccountModuleParts.Ortho;
			}
			AccountModuleData accountModuleData=AccountModuleReads.Read(new AccountModuleQuestion(patNum,isFamily,dateFrom) { Parts=accountModuleParts });
			while(accountModuleData.IsOlderLeft) {//as the module brings them in the background
				AccountModuleQuestion accountModuleQuestion=accountModuleData.MakeQuestionForOlder();
				ApiCall apiCall=accountModuleQuestion.MakeCall();
				apiCall.IsReread=true;//the account is open already: no second opening for the audit trail
				accountModuleData.AddOlder(accountModuleQuestion,AppointmentCalls.Send<JsonObject>(apiCall).Value!);
			}
			return Show(accountModuleData.LoadData,accountModuleData.ListCoverages,accountModuleData.GetInsEstimates(),accountModuleData.GetPayPlansOvercharged(),accountModuleData.GetProceduresNotComplete(),
				accountModuleData.GetServiceDateRows(isDetailed:true));
		}

		private static DataSet Show(AccountModules.LoadData loadData,List<CoverageLeft> listCoverages,DataTable tableInsEstimates,List<OpenPmsDentalBusiness.PayPlan> listPayPlansOvercharged,
			List<Procedure> listProceduresNotComplete,List<ServiceDateViewRow> listServiceDateViewRows)
		{
			DataSet dataSet=new DataSet();
			foreach((string name,string shown) in new[] { ("account","Entries"),("patient","Balances"),("payplan","PayPlans"),("Commlog","CommLog") }) {
				DataTable table=CopyAsText(loadData.DataSetMain.Tables[name]!,shown);
				//Nothing shows the first. The second is what the program sorts by, where the numbers of the rows are random; the answer comes sorted.
				foreach(string column in new[] { "MobileAppDeviceNum","dateTimeSort" }.Where(x => table.Columns.Contains(x))) {
					table.Columns.Remove(column);
				}
				dataSet.Tables.Add(table);
			}
			DataTable tableFacts=dataSet.Tables.Add("Facts");
			tableFacts.Columns.Add("Fact",typeof(object));
			tableFacts.Columns.Add("Value",typeof(object));
			foreach(DataRow dataRow in loadData.DataSetMain.Tables["misc"]!.Rows.Cast<DataRow>().Where(x => x["descript"].ToString()!="unearnedIncome")) {//the module sums the payments below instead
				string value=dataRow["value"].ToString()??"";
				tableFacts.Rows.Add(dataRow["descript"].ToString(),decimal.TryParse(value,out decimal amount) ? TreatPlanReads.ToShown(amount) : value);
			}
			Patient patientGuarantor=loadData.Fam.ListPats[0];
			foreach(string field in _arrayAging) {
				tableFacts.Rows.Add(field,TreatPlanReads.ToShown((double)typeof(Patient).GetField(field)!.GetValue(patientGuarantor)!));
			}
			tableFacts.Rows.Add("discount plan",loadData.DiscountPlan?.Description??"");
			tableFacts.Rows.Add("first ortho procedure",ReadResult.ToText(loadData.FirstOrthoProcDate));
			tableFacts.Rows.Add("overcharged plans",string.Join(",",listPayPlansOvercharged.Select(x => x.PayPlanNum).OrderBy(x => x)));
			tableFacts.Rows.Add("procedures not complete",string.Join(",",listProceduresNotComplete.OrderBy(x => x.ProcNum).Select(x => x.ProcNum+" "+x.CodeNum+" "+x.ToothNum+" "+ReadResult.ToText(x.ProcDate))));
			List<long> listDefNumsHidden=PaySplits.GetHiddenUnearnedDefNums();
			HashSet<long> hashSetFamily=loadData.Fam.ListPats.Select(x => x.PatNum).ToHashSet();
			List<PaySplit> listPaySplits=loadData.ListUnearnedSplits.FindAll(x => hashSetFamily.Contains(x.PatNum));//those of other families are not shown
			foreach(IGrouping<long,PaySplit> unearned in listPaySplits.Where(x => !listDefNumsHidden.Contains(x.UnearnedType)).GroupBy(x => x.UnearnedType).OrderBy(x => x.Key)) {
				tableFacts.Rows.Add("unearned of type "+unearned.Key,TreatPlanReads.ToShown(unearned.Sum(x => x.SplitAmt)));
			}
			decimal SumOf(string column) => tableInsEstimates.Rows.Cast<DataRow>().Sum(x => PIn.Decimal(x[column].ToString()));
			tableFacts.Rows.Add("expected of insurance",TreatPlanReads.ToShown(SumOf("InsPayEst")));
			tableFacts.Rows.Add("expected write-offs",TreatPlanReads.ToShown(SumOf("WriteOff")));
			TreatPlanReads.AddCoverages(dataSet,listCoverages.Take(2));
			dataSet.Tables.Add(FamilyReads.MakeRows("HiddenSplits",listPaySplits.Where(x => listDefNumsHidden.Contains(x.UnearnedType)),nameof(PaySplit.SplitNum),nameof(PaySplit.PayNum),nameof(PaySplit.PatNum),
				nameof(PaySplit.DatePay),nameof(PaySplit.SplitAmt),nameof(PaySplit.UnearnedType),nameof(PaySplit.ProvNum),nameof(PaySplit.ClinicNum),nameof(PaySplit.ProcNum),nameof(PaySplit.PayPlanNum)));
			dataSet.Tables.Add(FamilyReads.MakeRows("RepeatCharges",loadData.ArrRepeatCharges));
			dataSet.Tables.Add(FamilyReads.MakeRows("PatFields",loadData.ArrPatFields));
			AddServiceDates(dataSet,listServiceDateViewRows);
			return dataSet;
		}

		private static void AddServiceDates(DataSet dataSet,List<ServiceDateViewRow> listServiceDateViewRows) {
			DataTable tableServiceDates=dataSet.Tables.Add("ServiceDates");
			System.Reflection.FieldInfo[] arrayFields=typeof(ServiceDateViewRow).GetFields();
			arrayFields.ToList().ForEach(x => tableServiceDates.Columns.Add(x.Name,typeof(object)));
			listServiceDateViewRows.ForEach(x => tableServiceDates.Rows.Add(arrayFields.Select(y => y.GetValue(x) is decimal amount ? TreatPlanReads.ToShown(amount) : y.GetValue(x)??"").ToArray()));
		}

		///<summary>What nobody wrote is blank on both ways: the program's table has no value there, the one from the answer an empty text.</summary>
		private static DataTable CopyAsText(DataTable table,string name) {
			DataTable tableCopy=new DataTable(name);
			table.Columns.Cast<DataColumn>().ToList().ForEach(x => tableCopy.Columns.Add(x.ColumnName,typeof(object)));
			foreach(DataRow dataRow in table.Rows) {
				tableCopy.Rows.Add(table.Columns.Cast<DataColumn>().Select(x => ToText(x.ColumnName,dataRow[x])).ToArray<object>());
			}
			return tableCopy;
		}

		///<summary>Amounts as they are shown, without the last digits of a sum of doubles. A log entry without a source, an old row, is one of the first kind, as everywhere in the program.</summary>
		private static object ToText(string column,object value) {
			switch(value) {
				case DBNull _:
				case null:
					return "";
				case decimal amount:
					return TreatPlanReads.ToShown(amount);
				case double amount:
					return TreatPlanReads.ToShown(amount);
				case string text:
					return column=="CommSource" && text=="" ? "0" : text;
				default:
					return ReadResult.ToText(value);
			}
		}
		#endregion What the module shows
	}
}
