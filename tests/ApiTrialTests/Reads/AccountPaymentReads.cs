// READS-G10: the reads of the Account's payment windows (READS-ACCOUNTPAY, docs/port-notes/READS-ACCOUNTPAY.md): Edit Adjustment, stored and new, and the Recurring Charges History.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbAdjustment=OpenPmsDentalBusiness.Adjustment;
using DbPaySplit=OpenPmsDentalBusiness.PaySplit;
using DbPayPlanLink=OpenPmsDentalBusiness.PayPlanLink;
using DbRecurringCharge=OpenPmsDentalBusiness.RecurringCharge;

namespace ApiTrialTests.Reads {
	public static class AccountPaymentReads {
		public const string ADJUSTMENT="Edit Adjustment";
		public const string ADJUSTMENT_NEW="Edit Adjustment, a new one";
		public const string HISTORY="Recurring Charges History";
		private const string TABLE=ReadResult.NAME+".";
		private static readonly EnumPermType[] _arrayRightsModules={ EnumPermType.AccountModule,EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AppointmentsModule };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(ADJUSTMENT) { Operations=new[] { ApiOperations.GetAdjustmentEdit },Rights=_arrayRightsModules,Cases=x => GetAdjustments(x).Select(y => MakeCase(y.adjNum,0,y.procNum)) };
			yield return new ReadTrial(ADJUSTMENT_NEW) { Operations=new[] { ApiOperations.GetNewAdjustmentEdit },Rights=_arrayRightsModules,Cases=x => GetNewAdjustments(x).Select(y => MakeCase(0,y.patNum,y.procNum)) };
			yield return new ReadTrial(HISTORY) { Operations=new[] { ApiOperations.ListRecurringChargeHistory },Rights=new[] { EnumPermType.AccountModule },Cases=GetHistories };
		}

		#region Edit Adjustment
		private static ReadCase MakeCase(long adjNum,long patNum,long procNum) {
			AdjustmentQuestion adjustmentQuestion=adjNum==0 ? AdjustmentQuestion.OfNew(patNum,procNum) : AdjustmentQuestion.OfStored(adjNum,procNum);
			return new ReadCase((adjNum==0 ? "PatNum "+patNum : "AdjNum "+adjNum)+(procNum==0 ? "" : ", ProcNum "+procNum),() => ShowDirect(adjNum,patNum,procNum),
				() => Show(new AdjustmentData(adjustmentQuestion,SetupListCalls.Send<JsonObject>(adjustmentQuestion.MakeCall()).Value!)))
				{ Rules=new ReadRules { Keys={ [TABLE+"Splits"]="SplitNum",[TABLE+"Facts"]="Fact" } } };
		}

		///<summary>Those with the most splits, on a payment plan, of a discount plan, on the procedures with the most insurance, on none, and one with another procedure of the patient chosen.</summary>
		private static List<(long adjNum,long procNum)> GetAdjustments(ReadData readData) {
			List<(long,long)> listAsked=new[] { "SELECT adjustment.AdjNum FROM paysplit INNER JOIN adjustment ON adjustment.AdjNum=paysplit.AdjNum GROUP BY adjustment.AdjNum ORDER BY COUNT(*) DESC,adjustment.AdjNum LIMIT 3",
					"SELECT FKey FROM payplanlink INNER JOIN adjustment ON AdjNum=FKey WHERE LinkType="+(int)PayPlanLinkType.Adjustment+" ORDER BY FKey LIMIT 2",
					"SELECT AdjNum FROM adjustment INNER JOIN definition ON DefNum=AdjType WHERE ItemValue='dp' ORDER BY AdjNum LIMIT 2",
					"SELECT adjustment.AdjNum FROM adjustment INNER JOIN claimproc ON claimproc.ProcNum=adjustment.ProcNum WHERE adjustment.ProcNum!=0 GROUP BY adjustment.AdjNum ORDER BY COUNT(*) DESC,adjustment.AdjNum LIMIT 5",
					"SELECT AdjNum FROM adjustment WHERE ProcNum=0 ORDER BY AdjNum LIMIT 2" }
				.SelectMany(readData.GetNums).Distinct().Select(x => (x,0L)).ToList();
			foreach(long adjNum in readData.GetNums("SELECT AdjNum FROM adjustment WHERE EXISTS(SELECT 1 FROM procedurelog WHERE procedurelog.PatNum=adjustment.PatNum AND ProcStatus="+(int)ProcStat.C+" AND procedurelog.ProcNum!=adjustment.ProcNum) "
				+"ORDER BY AdjNum LIMIT 1"))
			{
				listAsked.Add((adjNum,readData.GetNums("SELECT procedurelog.ProcNum FROM procedurelog INNER JOIN adjustment ON adjustment.PatNum=procedurelog.PatNum WHERE AdjNum="+adjNum+" AND ProcStatus="+(int)ProcStat.C
					+" AND procedurelog.ProcNum!=adjustment.ProcNum ORDER BY procedurelog.ProcNum LIMIT 1")[0]));
			}
			return listAsked;
		}

		///<summary>On the procedures with the most insurance payments, and on none.</summary>
		private static IEnumerable<(long patNum,long procNum)> GetNewAdjustments(ReadData readData) {
			List<long> listProcNums=readData.GetNums("SELECT procedurelog.ProcNum FROM procedurelog INNER JOIN claimproc ON claimproc.ProcNum=procedurelog.ProcNum AND claimproc.PatNum=procedurelog.PatNum WHERE ProcStatus="+(int)ProcStat.C
				+" GROUP BY procedurelog.ProcNum ORDER BY COUNT(*) DESC,procedurelog.ProcNum LIMIT 3");
			List<(long,long)> listAsked=listProcNums.Select(x => (readData.GetNums("SELECT PatNum FROM procedurelog WHERE ProcNum="+x)[0],x)).ToList();
			return listAsked.Concat(listAsked.Take(1).Select(x => (x.Item1,0L)));
		}

		///<summary>As the window reads it: Patients.GetGuarForPat, PayPlanLinks, PaySplits with the days of their payments, and the procedure.</summary>
		private static DataSet ShowDirect(long adjNum,long patNum,long procNum) {
			DbAdjustment? adjustment=adjNum==0 ? null : Adjustments.GetOne(adjNum);
			Patient patientGuar=Patients.GetGuarForPat(adjustment?.PatNum??patNum);
			long procNumShown=procNum==0 ? adjustment?.ProcNum??0 : procNum;
			List<DbPaySplit> listPaySplits=adjNum==0 ? new List<DbPaySplit>() : PaySplits.GetForAdjustments(new List<long> { adjNum });
			listPaySplits.ForEach(x => x.DatePay=Payments.GetPayment(x.PayNum).PayDate);
			return Show(adjustment,procNumShown==0 ? new AdjustedProcedureFigures() : AdjustedProcedureFigures.GetFromDatabase(procNumShown,adjNum),listPaySplits,
				adjNum!=0 && PayPlanLinks.GetForFKeyAndLinkType(adjNum,PayPlanLinkType.Adjustment).Count>0,Programs.GetCur(ProgramName.Transworld).Enabled && Patients.IsGuarCollections(patientGuar.PatNum),patientGuar.ClinicNum);
		}

		private static DataSet Show(AdjustmentData adjustmentData) {
			return Show(adjustmentData.Adjustment,adjustmentData.Figures,adjustmentData.ListPaySplits,adjustmentData.IsOnPayPlan,adjustmentData.IsGuarantorInCollections,adjustmentData.ClinicNumGuarantor);
		}

		private static DataSet Show(DbAdjustment? adjustment,AdjustedProcedureFigures figures,IEnumerable<DbPaySplit> listPaySplits,bool isOnPayPlan,bool isInCollections,long clinicNumGuarantor) {
			if(adjustment!=null) {
				adjustment.ClinicNum=Math.Max(0,adjustment.ClinicNum);//a row of an earlier version can have a number below 0 for no clinic
			}
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Adjustment",new[] { adjustment }));
			DataTable tableFacts=new DataTable("Facts") { Columns={ { "Fact",typeof(string) },{ "Value",typeof(object) } } };
			tableFacts.Rows.Add("IsOnPayPlan",isOnPayPlan);
			tableFacts.Rows.Add("IsGuarantorInCollections",isInCollections);
			tableFacts.Rows.Add("ClinicNumGuarantor",Math.Max(0,clinicNumGuarantor));
			tableFacts.Rows.Add("ProcNum",figures.Procedure.ProcNum);
			tableFacts.Rows.Add("ProcDate",figures.Procedure.ProcDate);
			tableFacts.Rows.Add("ProvNum",figures.Procedure.ProvNum);
			tableFacts.Rows.Add("CodeNum",figures.Procedure.CodeNum);
			tableFacts.Rows.Add("ToothNum",figures.Procedure.ToothNum??"");
			tableFacts.Rows.Add("Fee",(decimal)figures.Procedure.ProcFeeTotal);
			tableFacts.Rows.Add("WriteOff",(decimal)figures.WriteOff);
			tableFacts.Rows.Add("InsPaid",(decimal)figures.InsPaid);
			tableFacts.Rows.Add("InsEst",(decimal)figures.InsEst);
			tableFacts.Rows.Add("Adjusted",(decimal)figures.Adjusted);
			tableFacts.Rows.Add("PatientPaid",(decimal)figures.PatientPaid);
			tableFacts.Rows.Add("PatientPortion",figures.PatientPortion);
			dataSet.Tables.Add(tableFacts);
			DataTable tableSplits=new DataTable("Splits") { Columns={ { "SplitNum",typeof(long) },{ "PayNum",typeof(long) },{ "DatePay",typeof(DateTime) },{ "ProvNum",typeof(long) },{ "SplitAmt",typeof(decimal) } } };
			foreach(DbPaySplit paySplit in listPaySplits) {
				tableSplits.Rows.Add(paySplit.SplitNum,paySplit.PayNum,paySplit.DatePay,paySplit.ProvNum,(decimal)paySplit.SplitAmt);
			}
			dataSet.Tables.Add(tableSplits);
			return dataSet;
		}
		#endregion Edit Adjustment

		#region Recurring Charges History
		///<summary>Of everything, and of the month that the window opens with; for each clinic.</summary>
		private static IEnumerable<ReadCase> GetHistories(ReadData readData) {
			foreach(long clinicNum in readData.GetClinicNums().Prepend(0).Distinct()) {
				foreach((DateTime dateFrom,DateTime dateTo) in new[] { (new DateTime(1990,1,1),readData.Now.Date.AddYears(1)),(readData.Now.Date.AddMonths(-1),readData.Now.Date) }) {
					yield return new ReadCase(dateFrom.ToString("yyyy-MM-dd")+" to "+dateTo.ToString("yyyy-MM-dd")+", ClinicNum "+clinicNum,() => ShowHistory(readData,dateFrom,dateTo,clinicNum),
						() => ShowHistory(ReadHistory(RecurringChargeReads.Ask(dateFrom,dateTo,clinicNum==0 ? null : new List<long> { clinicNum }))))
						{ Rules=new ReadRules { Keys={ [ReadResult.NAME]="RecurringChargeNum" },OrderColumns={ [ReadResult.NAME]="DateTimeCharge" } } };
				}
			}
		}

		///<summary>All its pages, as the window reads them.</summary>
		private static RecurringChargeHistoryData ReadHistory(ApiListQuestion apiListQuestion) {
			return System.Threading.Tasks.Task.Run(() => ApiScreenReads.ReadAsync(apiListQuestion.MakeCall(),new ApiScreenQuestion(false,ApiScreenWhy.Opened),x => new RecurringChargeHistoryData(x),System.Threading.CancellationToken.None,
				apiListQuestion.MakeCall)).GetAwaiter().GetResult().Body!;
		}

		private static DataTable ShowHistory(ReadData readData,DateTime dateFrom,DateTime dateTo,long clinicNum) {
			List<SQLWhere> listSQLWheres=new List<SQLWhere> { SQLWhere.CreateBetween(nameof(DbRecurringCharge.DateTimeCharge),dateFrom,dateTo,true) };
			List<long> listClinicNums=Clinics.GetClinicNumsLimit(readData.User,clinicNum==0 ? -1 : clinicNum);
			if(listClinicNums.Count>0) {
				listSQLWheres.Add(SQLWhere.CreateIn(nameof(DbRecurringCharge.ClinicNum),listClinicNums));
			}
			List<DbRecurringCharge> listRecurringCharges=RecurringCharges.GetMany(listSQLWheres).OrderBy(x => x.DateTimeCharge).ThenBy(x => x.RecurringChargeNum).ToList();
			List<Patient> listPatients=Patients.GetLimForPats(listRecurringCharges.Select(x => x.PatNum).ToList());
			return ShowHistory(listRecurringCharges,x => listPatients.Find(y => y.PatNum==x)?.GetNameLF(),x => Payments.GetPayment(x)==null);
		}

		private static DataTable ShowHistory(RecurringChargeHistoryData recurringChargeHistoryData) {
			return ShowHistory(recurringChargeHistoryData.ListRecurringCharges,recurringChargeHistoryData.GetPatientName,recurringChargeHistoryData.IsPaymentGone);
		}

		private static DataTable ShowHistory(List<DbRecurringCharge> listRecurringCharges,Func<long,string?> funcGetName,Func<long,bool> funcIsPaymentGone) {
			DataTable table=FamilyReads.MakeRows("Charges",listRecurringCharges.Select(x => (DbRecurringCharge?)x),nameof(DbRecurringCharge.RecurringChargeNum),nameof(DbRecurringCharge.PatNum),
				nameof(DbRecurringCharge.ClinicNum),nameof(DbRecurringCharge.DateTimeCharge),nameof(DbRecurringCharge.ChargeStatus),nameof(DbRecurringCharge.FamBal),nameof(DbRecurringCharge.PayPlanDue),
				nameof(DbRecurringCharge.TotalDue),nameof(DbRecurringCharge.RepeatAmt),nameof(DbRecurringCharge.ChargeAmt),nameof(DbRecurringCharge.UserNum),nameof(DbRecurringCharge.PayNum),
				nameof(DbRecurringCharge.CreditCardNum),nameof(DbRecurringCharge.ErrorMsg));
			table.Columns.Add("Name",typeof(object));
			table.Columns.Add("IsPaymentGone",typeof(object));
			for(int i=0;i<listRecurringCharges.Count;i++) {
				table.Rows[i]["Name"]=funcGetName(listRecurringCharges[i].PatNum)??"UNKNOWN";
				table.Rows[i]["IsPaymentGone"]=listRecurringCharges[i].PayNum!=0 && funcIsPaymentGone(listRecurringCharges[i].PayNum);
			}
			return table;
		}
		#endregion Recurring Charges History
	}
}
