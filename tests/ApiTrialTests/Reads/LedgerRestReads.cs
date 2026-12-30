// READS-G10: what the windows of payments ask that no other read compares (docs/port-notes/READS-PAYMENTS.md): the reports of X-Charge Reconcile, and the adjustments that a payment or a payment plan can be put on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using DbAdjustment=OpenPmsDentalBusiness.Adjustment;

namespace ApiTrialTests.Reads {
	public static class LedgerRestReads {
		public const string XCHARGE="X-Charge Reconcile";
		public const string ADJUSTMENTS="Select Adjustment";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(XCHARGE) { Operations=new[] { ApiOperations.ListXChargeDifferences },Rights=new[] { EnumPermType.Accounting },Cases=GetXChargeCases };
			yield return new ReadTrial(ADJUSTMENTS) { Operations=new[] { ApiRowTables.Get<DbAdjustment>().List! },Rights=new[] { EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT PatNum FROM adjustment WHERE PatNum IN (SELECT PatNum FROM patient) GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 8")
					.Concat(x.GetNums("SELECT DISTINCT adjustment.PatNum FROM adjustment INNER JOIN paysplit ON paysplit.AdjNum=adjustment.AdjNum INNER JOIN patient ON patient.PatNum=adjustment.PatNum ORDER BY adjustment.PatNum LIMIT 4"))
					.Concat(x.GetNums("SELECT DISTINCT adjustment.PatNum FROM adjustment INNER JOIN payplanlink ON payplanlink.LinkType="+(int)PayPlanLinkType.Adjustment+" AND payplanlink.FKey=adjustment.AdjNum INNER JOIN patient ON patient.PatNum=adjustment.PatNum ORDER BY adjustment.PatNum LIMIT 4"))
					.Distinct().Select(y => new ReadCase("PatNum "+y,() => ShowAdjustments(GetUnattached(y)),() => ShowAdjustments(ApiRows.List(new AdjustmentUnattachedFilter(y)))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="AdjNum" } } }) };
		}

		///<summary>As FormAdjustmentPicker: without those that a payment or a payment plan is on already.</summary>
		private static List<DbAdjustment> GetUnattached(long patNum) {
			List<DbAdjustment> listAdjustments=Adjustments.Refresh(patNum).ToList();
			List<PaySplit> listPaySplits=PaySplits.GetForAdjustments(listAdjustments.Select(x => x.AdjNum).ToList());
			List<long> listPayPlanAdjNums=PayPlanLinks.GetListForLinkTypeAndFKeys(PayPlanLinkType.Adjustment,listAdjustments.Select(x => x.AdjNum).ToList());
			return listAdjustments.FindAll(x => !listPaySplits.Exists(y => y.AdjNum==x.AdjNum) && !listPayPlanAdjNums.Contains(x.AdjNum));
		}

		private static DataTable ShowAdjustments(IEnumerable<DbAdjustment> adjustments) {
			return FamilyReads.MakeRows(ReadResult.NAME,adjustments.OrderBy(x => x.AdjDate).ThenBy(x => x.AdjNum),nameof(DbAdjustment.AdjNum),nameof(DbAdjustment.PatNum),nameof(DbAdjustment.AdjDate),nameof(DbAdjustment.AdjAmt),
				nameof(DbAdjustment.AdjType),nameof(DbAdjustment.ProvNum),nameof(DbAdjustment.ProcNum),nameof(DbAdjustment.AdjNote));
		}

		#region X-Charge
		///<summary>Each report of the window, for the days of the rows and for those of the payments.</summary>
		private static IEnumerable<ReadCase> GetXChargeCases(ReadData readData) {
			foreach(DateTime date in readData.GetDates("(SELECT DATE(TransactionDateTime) FROM xchargetransaction WHERE TransactionDateTime>'1880-01-01' ORDER BY TransactionDateTime DESC LIMIT 1) UNION "
				+"(SELECT DateEntry FROM payment WHERE DateEntry<=CURDATE() ORDER BY DateEntry DESC LIMIT 1)"))
			{
				DateTime dateFrom=new DateTime(date.Year,date.Month,1).AddMonths(-1);
				DateTime dateTo=date;
				ReadCase Make(string part,Func<DataTable> direct,Func<XChargeDifferences,DataTable> routed) {
					return new ReadCase(part+", "+ToDay(dateFrom)+" to "+ToDay(dateTo),() => Show(direct()),() => Show(routed(LedgerLists.ReadXCharge(part,dateFrom,dateTo)))) { Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } };
				}
				yield return Make("Rows",() => ReadRows(dateFrom,dateTo),x => LedgerLists.MakeXChargeRows(x.Rows));
				yield return Make("Payments",() => ReadPayments(dateFrom,dateTo),x => LedgerLists.MakeXChargePayments(x.Payments,x.Patients,isCounted:false));
				yield return Make("RowsWithoutPayment",() => XChargeTransactions.GetMissingPaymentsTable(dateFrom,dateTo),x => LedgerLists.MakeXChargeRows(x.RowsWithoutPayment));
				yield return Make("PaymentsWithoutRow",() => XChargeTransactions.GetMissingXTransTable(dateFrom,dateTo),x => LedgerLists.MakeXChargePayments(x.PaymentsWithoutRow,x.Patients,isCounted:false));
				yield return Make("Batches",() => ReadBatches(dateFrom,dateTo),x => {
					DataTable table=MakeBatchTable();
					(x.Batches??new List<XChargeDifferencesBatchesItem>()).ForEach(y => table.Rows.Add(y.BatchNum,TreatPlanReads.ToShown(y.Total),TreatPlanReads.ToShown(y.Sum),TreatPlanReads.ToShown(y.Difference)));
					return table;
				});
			}
		}

		private static string ToDay(DateTime date) => date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);

		private static string GetRange(DateTime dateFrom,DateTime dateTo) => " BETWEEN "+POut.Date(dateFrom)+" AND "+POut.Date(dateTo)+" ";

		///<summary>As FormXChargeReconcile.ShowImported.</summary>
		private static DataTable ReadRows(DateTime dateFrom,DateTime dateTo) {
			return DataCore.GetTable("SELECT TransactionDateTime,TransType,ClerkID,ItemNum,PatNum,CreditCardNum,Expiration,Result,CASE WHEN ResultCode IN('000','010') THEN Amount ELSE 0 END AS Amount FROM xchargetransaction "
				+"WHERE DATE(TransactionDateTime)"+GetRange(dateFrom,dateTo));
		}

		///<summary>As FormXChargeReconcile.ShowPayments.</summary>
		private static DataTable ReadPayments(DateTime dateFrom,DateTime dateTo) {
			return DataCore.GetTable("SELECT patient.PatNum,LName,FName,DateEntry,PayDate,PayNote,PayAmt FROM patient INNER JOIN payment ON payment.PatNum=patient.PatNum "
				+"INNER JOIN (SELECT ClinicNum,PropertyValue AS PaymentType FROM programproperty WHERE ProgramNum="+POut.Long(Programs.GetProgramNum(ProgramName.Xcharge))+" AND PropertyDesc='PaymentType') paytypes "
				+"ON paytypes.ClinicNum=payment.ClinicNum AND paytypes.PaymentType=payment.PayType WHERE DateEntry"+GetRange(dateFrom,dateTo));
		}

		///<summary>Only those that differ: the window says nothing of the others.</summary>
		private static DataTable ReadBatches(DateTime dateFrom,DateTime dateTo) {
			DataTable table=MakeBatchTable();
			foreach(DataRow dataRow in XChargeTransactions.GetXChargeTransactionValidateBatchData(dateFrom,dateTo).Rows.Cast<DataRow>().Where(x => PIn.Double(x["Difference"].ToString())!=0)) {
				table.Rows.Add(dataRow["BatchNum"].ToString(),ToAmount(dataRow["Total"]),ToAmount(dataRow["Summed"]),ToAmount(dataRow["Difference"]));
			}
			return table;
		}

		private static string ToAmount(object value) => TreatPlanReads.ToShown(PIn.Double(value.ToString()));

		private static DataTable MakeBatchTable() {
			DataTable table=new DataTable(ReadResult.NAME);
			new[] { "BatchNum","Total","Summed","Difference" }.ToList().ForEach(x => table.Columns.Add(x,typeof(object)));
			return table;
		}

		///<summary>Texts and amounts as the reports write them, in one order.</summary>
		private static DataTable Show(DataTable table) {
			DataTable tableShown=new DataTable(ReadResult.NAME);
			string[] arrayColumns=table.Columns.Cast<DataColumn>().Select(x => x.ColumnName).Where(x => !_arrayNotShown.Contains(x)).ToArray();
			arrayColumns.ToList().ForEach(x => tableShown.Columns.Add(x,typeof(object)));
			foreach(string[] row in table.Rows.Cast<DataRow>().Select(x => arrayColumns.Select(y => ToText(y,x[y])).ToArray()).OrderBy(x => string.Join("|",x),StringComparer.Ordinal)) {
				tableShown.Rows.Add(row.ToArray<object>());
			}
			return tableShown;
		}

		private static string ToText(string column,object value) {
			switch(value) {
				case DBNull _:
					return "";
				case DateTime dateTime:
					return dateTime.Year<1880 ? "" : dateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
				case double amount:
					return TreatPlanReads.ToShown(amount);
			}
			string text=value.ToString()??"";
			if(_arrayAmounts.Contains(column)) {
				return TreatPlanReads.ToShown(PIn.Double(text));
			}
			return _arrayDates.Contains(column) ? ToText("",PIn.DateT(text)) : text;
		}

		///<summary>Columns of the table that the report has not.</summary>
		private static readonly string[] _arrayNotShown={ "XChargeTransactionNum","CCEntry","ResultCode","CCType","ApprCode","BatchTotal" };
		private static readonly string[] _arrayAmounts={ "Amount","PayAmt" };
		private static readonly string[] _arrayDates={ "TransactionDateTime","DateEntry","PayDate" };
		#endregion X-Charge
	}
}
