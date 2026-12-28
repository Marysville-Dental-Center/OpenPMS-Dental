using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Linq;
using DataConnectionBase;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public class RpDPPOvercharged {

		public static DataTable GetDPPOvercharged(DateTime dateStart,DateTime dateEnd,List<long> listClinicNums,List<long> listProvNums,long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateStart,dateEnd,listClinicNums,listProvNums,patNum);
			}
			string query="SELECT payplan.DatePayPlanStart,"
				+"CONCAT(pat.LName,', ',pat.FName) AS 'patientName',CONCAT(guar.LName,', ',guar.FName) AS 'guarName',provider.Abbr AS 'provAbbr',";
				if(PrefC.HasClinicsEnabled) {
					//If the clinic is not hidden: get clinic.Abbr if it's not null, else use "unassigned".
					//If hidden: get clinic.Abbr and add "(hidden)" to it. Concatenating a null w/ a non-null still produces null, so if clinic.Abbr is null, use "unassigned".
					query+="IF(clinic.IsHidden=0,COALESCE(clinic.Abbr,'Unassigned'),COALESCE(CONCAT(clinic.Abbr,'(hidden)'),'Unassigned')) AS 'clinicAbbr',";
				}
				query+="CASE payplanlink.LinkType "
					+"WHEN "+POut.Int((int)PayPlanLinkType.Adjustment)+" THEN 'adjustment' "
					+"WHEN "+POut.Int((int)PayPlanLinkType.Procedure)+" THEN procedurecode.ProcCode "
					+"ELSE '' END AS 'description',"
				+"IF(payplanlink.AmountOverride!=0,'X','') AS 'overridden',"
				//What the plan was to charge is the plan's own calculation: SetPlanAmounts fills it in.
				+"0E0 AS 'patPortion',"
				+"COALESCE(sumsplitoutside.SumSplitOutside,0) AS 'patPaidOutsidePlan',"
				+"0E0 AS 'patPortionOnPlan',"
				+"COALESCE(sumpayplancharge.SumPayPlanCharge,0) AS 'planDebits',"
				+"0E0 AS 'amtOvercharged',"
				+"COALESCE(sumsplitonplan.SumSplitOnPlan,0) AS 'patPaidOnPlan',"
				+"0E0 AS 'amtOverpaid',"
				+"pat.PatNum,payplan.PayPlanNum,provider.ProvNum,COALESCE(clinic.ClinicNum,0) AS 'ClinicNum',payplan.Guarantor,payplanlink.LinkType,payplanlink.FKey,payplanlink.PayPlanLinkNum,"
				+"payplanlink.AmountOverride "
				+"FROM payplanlink "
				+"LEFT JOIN payplan ON payplan.PayPlanNum=payplanlink.PayPlanNum "
				+"LEFT JOIN patient pat ON pat.PatNum=payplan.PatNum "
				+"LEFT JOIN patient guar ON guar.PatNum=payplan.Guarantor "
				+"LEFT JOIN procedurelog ON procedurelog.ProcNum=payplanlink.FKey AND payplanlink.LinkType="+POut.Int((int)PayPlanLinkType.Procedure)+" "
				+"LEFT JOIN adjustment ON adjustment.AdjNum=payplanlink.FKey AND payplanlink.LinkType="+POut.Int((int)PayPlanLinkType.Adjustment)+" "
				+"LEFT JOIN provider ON provider.ProvNum=procedurelog.ProvNum OR provider.ProvNum=adjustment.ProvNum "
				+"LEFT JOIN clinic ON clinic.ClinicNum=procedurelog.ClinicNum OR clinic.ClinicNum=adjustment.ClinicNum "
				+"LEFT JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum "
				//The splits by the plan's item, one row each: a procedure's whatever adjustment they name too, an adjustment's by the adjustment, those up to the day it was put on the plan.
				+"LEFT JOIN (SELECT itemlink.PayPlanLinkNum,SUM(paysplit.SplitAmt) AS 'SumSplitOutside' FROM payplanlink itemlink "
					+"INNER JOIN paysplit ON paysplit.ProcNum=itemlink.FKey AND paysplit.PayPlanNum=0 AND paysplit.PayPlanChargeNum=0 "
					+"WHERE itemlink.LinkType="+POut.Int((int)PayPlanLinkType.Procedure)+" GROUP BY itemlink.PayPlanLinkNum "
					+"UNION ALL SELECT itemlink.PayPlanLinkNum,SUM(paysplit.SplitAmt) FROM payplanlink itemlink "
					+"INNER JOIN paysplit ON paysplit.AdjNum=itemlink.FKey AND paysplit.AdjNum>0 AND paysplit.PayPlanNum=0 AND paysplit.PayPlanChargeNum=0 AND paysplit.DatePay<=itemlink.SecDateTEntry "
					+"WHERE itemlink.LinkType="+POut.Int((int)PayPlanLinkType.Adjustment)+" GROUP BY itemlink.PayPlanLinkNum) AS sumsplitoutside "
					+"ON sumsplitoutside.PayPlanLinkNum=payplanlink.PayPlanLinkNum "
				+"LEFT JOIN (SELECT "+POut.Int((int)PayPlanLinkType.Procedure)+" AS 'LinkType',paysplit.ProcNum AS 'FKey',paysplit.PayPlanNum,SUM(paysplit.SplitAmt) AS 'SumSplitOnPlan' "
					+"FROM paysplit WHERE paysplit.PayPlanNum!=0 AND paysplit.ProcNum!=0 GROUP BY paysplit.ProcNum,paysplit.PayPlanNum "
					+"UNION ALL SELECT "+POut.Int((int)PayPlanLinkType.Adjustment)+",paysplit.AdjNum,paysplit.PayPlanNum,SUM(paysplit.SplitAmt) "
					+"FROM paysplit WHERE paysplit.PayPlanNum!=0 AND paysplit.AdjNum!=0 GROUP BY paysplit.AdjNum,paysplit.PayPlanNum) AS sumsplitonplan "
					+"ON sumsplitonplan.LinkType=payplanlink.LinkType AND sumsplitonplan.FKey=payplanlink.FKey AND sumsplitonplan.PayPlanNum=payplanlink.PayPlanNum "
				+"LEFT JOIN (SELECT payplancharge.PayPlanNum,payplancharge.FKey,payplancharge.LinkType,SUM(payplancharge.Principal) AS 'SumPayPlanCharge' "
					+"FROM payplancharge WHERE payplancharge.ChargeType="+POut.Int((int)PayPlanChargeType.Debit)+" "
					+"GROUP BY payplancharge.PayPlanNum,payplancharge.FKey,payplancharge.LinkType) AS sumpayplancharge "
					+"ON sumpayplancharge.PayPlanNum=payplanlink.PayPlanNum AND sumpayplancharge.FKey=payplanlink.FKey AND sumpayplancharge.LinkType=payplanlink.LinkType "
				+"WHERE payplan.DatePayPlanStart BETWEEN "+POut.Date(dateStart)+" AND "+POut.Date(dateEnd);
				if(patNum!=0) {//If no Patient is selected, show all patients
					query+=" AND payplan.PatNum="+POut.Long(patNum);
				}
			DataTable result=ReportsComplex.RunFuncOnReportServer(() => Db.GetTable(query));
			//Get all distinct PayPlanNums from resulting table.
			List<long> listPayPlanNumsInTable=result.AsEnumerable().Select(x => x.Field<long>("PayPlanNum")).Distinct().ToList();
			SetPlanAmounts(result,ReportsComplex.RunFuncOnReportServer(() => PayPlanProductionEntry.GetProductionForLinks(PayPlanLinks.GetForPayPlans(listPayPlanNumsInTable))));
			//Remove any PayPlanNums from list that are for plans that aren't overcharged.
			listPayPlanNumsInTable.RemoveAll(x =>
				result.AsEnumerable().Where(y => y.Field<long>("PayPlanNum").Equals(x)).Sum(y => y.Field<double>("planDebits")) <=
				result.AsEnumerable().Where(z => z.Field<long>("PayPlanNum").Equals(x)).Sum(z => z.Field<double?>("patPortionOnPlan")??0));//null for a procedure or an adjustment that is gone
			//Keep only the rows that are for overcharged pay plans and for production entries that pass the clinic and provider filters.
			List<DataRow> listRows=result.AsEnumerable().Where(x => listPayPlanNumsInTable.Contains(x.Field<long>("PayPlanNum"))
				&& CompareDecimal.IsGreaterThanZero(x.Field<double?>("amtOvercharged")??0)
				&& (listClinicNums.IsNullOrEmpty() || Clinics.IsInClinics(x.Field<long>("ClinicNum"),listClinicNums)) 
				&& (listProvNums.IsNullOrEmpty() || listProvNums.Contains(x.Field<long?>("ProvNum")??0)))
				.OrderBy(x => x.Field<DateTime>("DatePayPlanStart")).ThenBy(x => x.Field<long>("PayPlanNum")).ToList();
			if(listRows.Any()) {//Need to make sure we have rows before copying to data table, otherwise error occurs.
				result=listRows.CopyToDataTable();
			}
			else {//Just copy structure of table if now rows are present after filtering.
				result=result.Clone();
			}
			return ReportsComplex.SetUnassigned(result,"provAbbr");
		}

		///<summary>Fills in what each plan was to charge for each of its items, by the plan's own calculation (PayPlanProductionEntry), so that a plan that charged by it is never overcharged: Fix writes
		///charges. Empty for an item that is no longer in the database, unless the plan has an amount of its own for it.</summary>
		private static void SetPlanAmounts(DataTable table,List<PayPlanProductionEntry> listPayPlanProductionEntries) {
			Dictionary<long,PayPlanProductionEntry> dictEntries=listPayPlanProductionEntries.ToDictionary(x => x.LinkedCredit.PayPlanLinkNum);
			string[] arrayColumns=new[] { "patPortion","patPortionOnPlan","amtOvercharged","amtOverpaid" };
			foreach(string column in arrayColumns) {
				table.Columns[column].ReadOnly=false;
				table.Columns[column].AllowDBNull=true;
			}
			foreach(DataRow row in table.Rows) {
				dictEntries.TryGetValue(row.Field<long>("PayPlanLinkNum"),out PayPlanProductionEntry entry);
				double amountOverride=row.Field<double>("AmountOverride");
				if(entry==null && amountOverride==0) {
					foreach(string column in arrayColumns) {
						row[column]=DBNull.Value;
					}
					continue;
				}
				double amountOnPlan=entry==null ? amountOverride : (double)Math.Round(entry.GetAmountAttached(),2);
				row["patPortion"]=entry==null ? DBNull.Value : (object)Math.Round((double)entry.AmountOriginal+row.Field<double>("patPaidOutsidePlan"),2);
				row["patPortionOnPlan"]=amountOnPlan;
				row["amtOvercharged"]=Math.Abs(Math.Min(Math.Round(amountOnPlan-row.Field<double>("planDebits"),2),0));
				row["amtOverpaid"]=Math.Abs(Math.Min(Math.Round(amountOnPlan-row.Field<double>("patPaidOnPlan"),2),0));
			}
		}
	}
}
