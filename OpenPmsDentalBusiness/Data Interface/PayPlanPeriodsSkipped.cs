// The skipped periods of dynamic payment plans (docs/specs/api-ledger.md, section 9, number 75; owner, 2026-12-24: "Stays deleted"). A dynamic
// plan makes a period's charge when the plan has none on the period's date, so a charge deleted on its own day was made again, with the terms of
// that moment. A period whose charge staff deleted or moved to another date gets a row of the fork table payplanperiodskipped, and counts from then
// on like one that has its charge: the amount stays owed, and the plan ends a period later. This class is the one place that reads and writes it:
// PayPlanCharges marks before it deletes or moves a charge, PayPlanEdit asks when it works out the charges to come, and PayPlans.Delete clears it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>A period of a dynamic payment plan that gets no charge (a row of payplanperiodskipped).</summary>
	public class PayPlanPeriodSkipped {
		public long PayPlanPeriodSkippedNum;
		public long PayPlanNum;
		///<summary>The date of the period's charge.</summary>
		public DateTime PeriodDate;
		///<summary>FK to userod.UserNum. Who deleted or moved the charge.</summary>
		public long SecUserNumEntry;
		public DateTime SecDateTEntry;
	}

	///<summary>The skipped periods of dynamic payment plans.</summary>
	public class PayPlanPeriodsSkipped {
		///<summary>The skipped periods of these plans, by date. Nothing is asked of the database for a plan that is not saved.</summary>
		public static List<PayPlanPeriodSkipped> GetForPayPlans(List<long> listPayPlanNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<PayPlanPeriodSkipped>>(MethodBase.GetCurrentMethod(),listPayPlanNums);
			}
			List<long> listPayPlanNumsSaved=listPayPlanNums.Where(x => x>0).Distinct().ToList();
			if(listPayPlanNumsSaved.Count==0) {
				return new List<PayPlanPeriodSkipped>();
			}
			DataTable table=Db.GetTable("SELECT * FROM payplanperiodskipped WHERE PayPlanNum IN ("+string.Join(",",listPayPlanNumsSaved.Select(x => POut.Long(x)))+") "
				+"ORDER BY PayPlanNum,PeriodDate");
			return table.Rows.Cast<DataRow>().Select(x => new PayPlanPeriodSkipped {
				PayPlanPeriodSkippedNum=PIn.Long(x["PayPlanPeriodSkippedNum"].ToString()),
				PayPlanNum=PIn.Long(x["PayPlanNum"].ToString()),
				PeriodDate=PIn.Date(x["PeriodDate"].ToString()),
				SecUserNumEntry=PIn.Long(x["SecUserNumEntry"].ToString()),
				SecDateTEntry=PIn.DateT(x["SecDateTEntry"].ToString()),
			}).ToList();
		}

		///<summary>The dates of the plan's skipped periods.</summary>
		public static List<DateTime> GetDates(long payPlanNum) {
			Meth.NoCheckMiddleTierRole();
			if(Api.Ledger.LedgerRows.IsOn()) {//PLAIN-READS
				return Api.Ledger.LedgerRows.GetDatesSkipped(payPlanNum);
			}
			return GetForPayPlans(new List<long> { payPlanNum }).Select(x => x.PeriodDate.Date).ToList();
		}

		///<summary>Marks the periods of these charges as skipped, by the dates the database has for them. Called before a person's delete of a charge, or before
		///a save that moves it to another date. Only for dynamic plans, and never for a down payment, which is no period's charge. A period that is marked
		///already stays as it was.</summary>
		public static void MarkForCharges(List<long> listPayPlanChargeNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listPayPlanChargeNums);
				return;
			}
			List<long> listPayPlanChargeNumsSaved=listPayPlanChargeNums.Where(x => x>0).Distinct().ToList();
			if(listPayPlanChargeNumsSaved.Count==0) {
				return;
			}
			Api.Ledger.LedgerCalls.CheckDirect("PayPlanPeriodsSkipped.MarkForCharges");//routed, the API marks the period with the delete or the move
			Db.NonQ("INSERT IGNORE INTO payplanperiodskipped (PayPlanNum,PeriodDate,SecUserNumEntry,SecDateTEntry) "
				+"SELECT DISTINCT payplancharge.PayPlanNum,payplancharge.ChargeDate,"+POut.Long(Security.CurUser?.UserNum??0)+",NOW() "
				+"FROM payplancharge "
				+"INNER JOIN payplan ON payplan.PayPlanNum=payplancharge.PayPlanNum AND payplan.IsDynamic=1 "
				+"WHERE payplancharge.PayPlanChargeNum IN ("+string.Join(",",listPayPlanChargeNumsSaved.Select(x => POut.Long(x)))+") "
				+"AND payplancharge.IsDownPayment=0 AND payplancharge.ChargeType="+POut.Int((int)PayPlanChargeType.Debit));
		}

		///<summary>Called when the plan was deleted.</summary>
		public static void DeleteForPayPlan(long payPlanNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),payPlanNum);
				return;
			}
			Api.Ledger.LedgerCalls.CheckDirect("PayPlanPeriodsSkipped.DeleteForPayPlan");
			Db.NonQ("DELETE FROM payplanperiodskipped WHERE PayPlanNum="+POut.Long(payPlanNum));
		}
	}
}
