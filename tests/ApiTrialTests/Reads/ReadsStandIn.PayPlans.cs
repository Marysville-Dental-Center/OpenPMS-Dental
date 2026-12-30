// READS-G10: the answers of the payment plan windows (READS-PAYMENTS), by the rules of the specification and with questions of its own to the database, not the program's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
using PayPlanLink=OpenPmsDentalBusiness.PayPlanLink;
using PaySplit=OpenPmsDentalBusiness.PaySplit;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		///<summary>Null: none of these.</summary>
		private static JsonObject? AnswerPayPlans(MySqlConnection mySqlConnection,ApiOperation apiOperation,string path,Dictionary<string,string> dictQuery) {
			return apiOperation==ApiOperations.GetPayPlanEdit ? MakePayPlan(mySqlConnection,long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture),0)
				: apiOperation==ApiOperations.GetNewPayPlanEdit ? MakePayPlan(mySqlConnection,0,long.Parse(dictQuery["PatNum"],CultureInfo.InvariantCulture))
				: apiOperation==ApiOperations.GetAccountCharges ? MakeAccountCharges(mySqlConnection,long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture),dictQuery.ContainsKey("Unattached")) : null;
		}

		private static JsonArray ToRows<T>(IEnumerable<T> rows) where T:TableBase {
			return ToArray(rows.Select(x => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<T>(),x);
				if(jsonObject["ClinicNum"] is JsonNode jsonNode) {
					jsonObject["ClinicNum"]=ToClinic((long)jsonNode);
				}
				return jsonObject;
			}));
		}

		private static JsonObject MakePayPlan(MySqlConnection mySqlConnection,long payPlanNum,long patNum) {
			PayPlan? payPlan=payPlanNum==0 ? null : GetRows<PayPlan>(mySqlConnection,"SELECT * FROM payplan WHERE PayPlanNum="+payPlanNum).FirstOrDefault();
			if(payPlan==null && payPlanNum!=0) {
				return MakeGone();
			}
			patNum=payPlan?.PatNum??patNum;
			string ofPlan="PayPlanNum="+payPlanNum+" AND PayPlanNum!=0";
			List<PaySplit> listPaySplits=GetRows<PaySplit>(mySqlConnection,"SELECT * FROM paysplit WHERE "+ofPlan+" ORDER BY DatePay,SplitNum").ToList();
			DataRow? dataRowPlan=payPlan==null || payPlan.PlanNum==0 ? null : GetTable(mySqlConnection,"SELECT insplan.PlanNum,InsSubNum,Subscriber,insplan.CarrierNum,CarrierName FROM inssub INNER JOIN insplan ON insplan.PlanNum="
				+payPlan.PlanNum+" INNER JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum WHERE InsSubNum="+payPlan.InsSubNum).Select().FirstOrDefault();
			long guarantor=GetNums(mySqlConnection,"SELECT Guarantor FROM patient WHERE PatNum="+patNum).Single();
			string others=string.Join(",",new[] { patNum,payPlan?.Guarantor??0,dataRowPlan==null ? 0 : ToNum(dataRowPlan["Subscriber"]) });
			decimal ToMoney(object value) => Convert.ToDecimal(value,CultureInfo.InvariantCulture);
			return new JsonObject { ["PatNum"]=patNum,["Type"]=payPlan==null ? null : payPlan.PlanNum!=0 ? "Insurance" : payPlan.IsDynamic ? "Dynamic" : "Patient",
				["PayPlan"]=payPlan==null ? null : ApiRowValues.ToJson(ApiRowTables.Get<PayPlan>(),payPlan),["WholeETag"]=payPlan==null ? null : "\"sample\"",
				["Charges"]=ToRows(GetRows<PayPlanCharge>(mySqlConnection,"SELECT * FROM payplancharge WHERE "+ofPlan+" ORDER BY ChargeDate,PayPlanChargeNum")),
				["Links"]=ToRows(GetRows<PayPlanLink>(mySqlConnection,"SELECT * FROM payplanlink WHERE "+ofPlan+" ORDER BY PayPlanLinkNum")),["IsUnfinished"]=false,["Figures"]=payPlan?.IsDynamic==true ? new JsonObject { ["Type"]="Dynamic",["PayPlanNum"]=payPlanNum,["PatNum"]=patNum,["Date"]=null,["IsClosed"]=payPlan.IsClosed,["IsOvercharged"]=false } : null,["Splits"]=ToRows(listPaySplits),
				["Payments"]=ToArray(GetTable(mySqlConnection,"SELECT DISTINCT payment.PayNum,PayType,CheckNum,PayAmt FROM payment INNER JOIN paysplit USING (PayNum) WHERE paysplit."+ofPlan.Replace("AND ","AND paysplit.")).Select()
					.Select(x => new JsonObject { ["PayNum"]=ToNum(x["PayNum"]),["PayType"]=ToKey(ToNum(x["PayType"])),["CheckNum"]=x["CheckNum"] as string??"",["PayAmt"]=ToMoney(x["PayAmt"]) })),
				["InsurancePayments"]=ToArray(GetTable(mySqlConnection,"SELECT claimproc.ClaimNum,DateCP,claimproc.ClaimPaymentNum,claimproc.ProvNum,SUM(InsPayAmt) AS Amount,MAX(CheckNum) AS CheckNum,MAX(PayType) AS PayType,"
					+"MAX(CheckAmt) AS CheckAmt FROM claimproc LEFT JOIN claimpayment ON claimpayment.ClaimPaymentNum=claimproc.ClaimPaymentNum WHERE "+ofPlan+" AND Status IN ("+(int)ClaimProcStatus.Received+","
					+(int)ClaimProcStatus.Supplemental+","+(int)ClaimProcStatus.CapClaim+") GROUP BY claimproc.ClaimNum,DateCP,claimproc.ClaimPaymentNum,claimproc.ProvNum ORDER BY DateCP").Select()
					.Select(x => new JsonObject { ["ClaimNum"]=ToNum(x["ClaimNum"]),["DateCP"]=ToDateOrNull(x["DateCP"]),["ClaimPaymentNum"]=ToKey(ToNum(x["ClaimPaymentNum"])),
						["CheckNum"]=x["CheckNum"]==DBNull.Value ? null : (string)x["CheckNum"],["PayType"]=x["PayType"]==DBNull.Value ? null : ToKey(ToNum(x["PayType"])),
						["CheckAmt"]=x["CheckAmt"]==DBNull.Value ? null : (JsonNode)ToMoney(x["CheckAmt"]),["ProvNum"]=ToKey(ToNum(x["ProvNum"])),["InsPayAmt"]=ToMoney(x["Amount"]) })),
				["InsurancePlan"]=dataRowPlan==null ? null : new JsonObject { ["PlanNum"]=ToNum(dataRowPlan["PlanNum"]),["InsSubNum"]=ToNum(dataRowPlan["InsSubNum"]),["Subscriber"]=ToNum(dataRowPlan["Subscriber"]),
					["CarrierNum"]=ToNum(dataRowPlan["CarrierNum"]),["CarrierName"]=dataRowPlan["CarrierName"] as string??"",
					["IsOfFamily"]=GetNums(mySqlConnection,"SELECT PatNum FROM patient WHERE Guarantor="+guarantor+" AND (PatNum="+ToNum(dataRowPlan["Subscriber"])+" OR PatNum IN (SELECT PatNum FROM patplan WHERE InsSubNum="
						+payPlan!.InsSubNum+"))").Any() },
				["Production"]=MakeProduction(mySqlConnection,payPlanNum),["Projected"]=new JsonArray(),["ChargesDue"]=false,["OrthoCaseNum"]=null,["Signature"]=null,["ProvNum"]=null,["ClinicNum"]=null,["IsGuarantorInCollections"]=false,
				["Patients"]=ToArray(GetTable(mySqlConnection,"SELECT PatNum,LName,FName,MiddleI,Preferred,Guarantor,PriProv,ClinicNum,PatStatus FROM patient WHERE PatNum IN ("+others+") OR (Guarantor="+guarantor+" AND PatStatus!="
					+(int)PatientStatus.Deleted+") ORDER BY PatNum").Select().Select(x => new JsonObject { ["PatNum"]=ToNum(x["PatNum"]),["LName"]=x["LName"] as string??"",["FName"]=x["FName"] as string??"",["MiddleI"]=x["MiddleI"] as string??"",
						["Preferred"]=x["Preferred"] as string??"",["Guarantor"]=ToNum(x["Guarantor"]),["PriProv"]=ToKey(ToNum(x["PriProv"])),["ClinicNum"]=ToClinic(ToNum(x["ClinicNum"])),
						["PatStatus"]=((PatientStatus)ToNum(x["PatStatus"])).ToString(),["IsInFamily"]=ToNum(x["Guarantor"])==guarantor,["IsInSuperFamily"]=false,["IsMerged"]=false })),
				["Covers"]=MakePatNums(new[] { patNum }) };
		}

		///<summary>What each is worth to the plan: what the patient owes of it without what was paid on plans; of an adjustment what was not paid before it was put on the plan.</summary>
		private static JsonArray MakeProduction(MySqlConnection mySqlConnection,long payPlanNum) {
			List<JsonObject> listProduction=new List<JsonObject>();
			foreach(PayPlanLink payPlanLink in GetRows<PayPlanLink>(mySqlConnection,"SELECT * FROM payplanlink WHERE PayPlanNum="+payPlanNum+" AND PayPlanNum!=0 ORDER BY PayPlanLinkNum")) {
				JsonObject jsonObject=new JsonObject { ["PayPlanLinkNum"]=payPlanLink.PayPlanLinkNum,["LinkType"]=payPlanLink.LinkType.ToString(),["FKey"]=payPlanLink.FKey,["DateCredit"]=ToDateOrNull(payPlanLink.SecDateTEntry.Date),
					["AmountOverride"]=payPlanLink.AmountOverride==0 ? null : (JsonNode)(decimal)payPlanLink.AmountOverride,["CodeNum"]=null,["ToothNum"]="",["Descript"]="",["AdjType"]=null,["Charged"]=0,["Paid"]=0 };
				if(payPlanLink.LinkType==PayPlanLinkType.Procedure) {
					JsonObject? jsonObjectProcedure=MakeAdjustedProcedure(mySqlConnection,payPlanLink.FKey,0);
					if(jsonObjectProcedure==null) {
						continue;//the procedure is gone: the plan has no production for its link
					}
					jsonObject["PatNum"]=GetNums(mySqlConnection,"SELECT PatNum FROM procedurelog WHERE ProcNum="+payPlanLink.FKey).Single();
					jsonObject["DateProduction"]=jsonObjectProcedure["ProcDate"]?.DeepClone();
					jsonObject["ProvNum"]=jsonObjectProcedure["ProvNum"]?.DeepClone();
					jsonObject["ClinicNum"]=jsonObjectProcedure["ClinicNum"]?.DeepClone();
					jsonObject["CodeNum"]=jsonObjectProcedure["CodeNum"]!.DeepClone();
					jsonObject["Amount"]=(decimal)jsonObjectProcedure["PatientPortion"]!+GetSum(mySqlConnection,"SELECT SUM(SplitAmt) FROM paysplit WHERE ProcNum="+payPlanLink.FKey+" AND (PayPlanNum!=0 OR PayPlanChargeNum!=0)");
				}
				else {
					DataRow? dataRow=payPlanLink.LinkType!=PayPlanLinkType.Adjustment ? null
						: GetTable(mySqlConnection,"SELECT PatNum,AdjDate,ProvNum,ClinicNum,AdjType,AdjAmt FROM adjustment WHERE AdjNum="+payPlanLink.FKey).Select().FirstOrDefault();
					if(dataRow==null) {
						continue;//the adjustment is gone, or an old link of no kind: no production either, as the program has it (PayPlanProductionEntry.GetProductionForLinks)
					}
					jsonObject["PatNum"]=ToNum(dataRow["PatNum"]);
					jsonObject["DateProduction"]=ToDateOrNull(dataRow["AdjDate"]);
					jsonObject["ProvNum"]=ToKey(ToNum(dataRow["ProvNum"]));
					jsonObject["ClinicNum"]=ToClinic(ToNum(dataRow["ClinicNum"]));
					jsonObject["AdjType"]=ToNum(dataRow["AdjType"]);
					jsonObject["Amount"]=Convert.ToDecimal(dataRow["AdjAmt"],CultureInfo.InvariantCulture)-GetSum(mySqlConnection,"SELECT SUM(SplitAmt) FROM paysplit INNER JOIN payplanlink ON PayPlanLinkNum="+payPlanLink.PayPlanLinkNum
						+" WHERE AdjNum="+payPlanLink.FKey+" AND paysplit.PayPlanNum=0 AND PayPlanChargeNum=0 AND DatePay<=payplanlink.SecDateTEntry");
				}
				listProduction.Add(jsonObject);
			}
			return ToArray(listProduction);
		}

		///<summary>For what can be put on a dynamic plan: the patient's procedures and adjustments that are on no plan and have something left, only by what is attached to them.</summary>
		private static JsonArray MakeUnattached(MySqlConnection mySqlConnection,long patNum,List<JsonObject> listCharges) {
			List<long> listProcNumsOnPlans=GetNums(mySqlConnection,"SELECT ProcNum FROM payplancharge WHERE ProcNum!=0 AND ChargeType="+(int)PayPlanChargeType.Credit+" UNION SELECT FKey FROM payplanlink WHERE LinkType="+(int)PayPlanLinkType.Procedure).ToList();
			List<JsonObject> listUnattached=listCharges.Where(x => (long)x["PatNum"]! ==patNum && !listProcNumsOnPlans.Contains((long)x["ProcNum"]!) && (decimal)x["LeftAttached"]! !=0).ToList();
			listUnattached.ForEach(x => x["Left"]=null);
			foreach(DataRow dataRow in GetTable(mySqlConnection,"SELECT AdjNum,AdjDate,ProcNum,ProvNum,ClinicNum,AdjType,AdjAmt,AdjAmt-COALESCE((SELECT SUM(SplitAmt) FROM paysplit WHERE (paysplit.AdjNum=adjustment.AdjNum OR (paysplit.AdjNum=0 AND paysplit.ProcNum!=0 "
				+"AND paysplit.ProcNum=adjustment.ProcNum)) AND paysplit.PatNum=adjustment.PatNum AND paysplit.ProvNum=adjustment.ProvNum AND paysplit.ClinicNum=adjustment.ClinicNum),0) AS LeftOver FROM adjustment WHERE PatNum="
				+patNum+" AND ((ProcNum=0 AND AdjAmt>0) OR (ProcNum!=0 AND ProcNum NOT IN (SELECT ProcNum FROM procedurelog WHERE ProcStatus IN ("+(int)ProcStat.C+","+(int)ProcStat.TP+"))))"
				+" AND AdjNum NOT IN (SELECT FKey FROM payplanlink WHERE LinkType="+(int)PayPlanLinkType.Adjustment+") HAVING LeftOver!=0 ORDER BY AdjNum").Select())
			{
				listUnattached.Add(new JsonObject { ["Type"]="Adjustment",["AdjNum"]=ToNum(dataRow["AdjNum"]),["ProcNum"]=ToKey(ToNum(dataRow["ProcNum"])),["AdjType"]=ToNum(dataRow["AdjType"]),["Date"]=ToDateOrNull(dataRow["AdjDate"]),["PatNum"]=patNum,
					["ProvNum"]=ToKey(ToNum(dataRow["ProvNum"])),["ClinicNum"]=ToClinic(ToNum(dataRow["ClinicNum"])),["AmountOriginal"]=Convert.ToDecimal(dataRow["AdjAmt"],CultureInfo.InvariantCulture),
					["AmountAvailable"]=Convert.ToDecimal(dataRow["AdjAmt"],CultureInfo.InvariantCulture),["LeftAttached"]=Convert.ToDecimal(dataRow["LeftOver"],CultureInfo.InvariantCulture),["Left"]=null,["Splits"]=new JsonArray(),
					["OnPlans"]=new JsonArray() });
			}
			return ToArray(listUnattached);
		}

		///<summary>The procedures of the family, planned ones too, for data without insurance payments by total: less what is attached to each (its insurance, adjustments, payments and plans), and then less the family's
		///payments and adjustments below 0 that are on nothing, which pay the oldest of the same patient, provider and clinic first. Of one patient after the other, by day.</summary>
		private static JsonObject MakeAccountCharges(MySqlConnection mySqlConnection,long patNum,bool isUnattached) {
			long guarantor=GetNums(mySqlConnection,"SELECT Guarantor FROM patient WHERE PatNum="+patNum).Single();
			string ofFamily="PatNum IN (SELECT PatNum FROM patient WHERE Guarantor="+guarantor+")";
			List<JsonObject> listCharges=new List<JsonObject>();
			foreach(DataRow dataRow in GetTable(mySqlConnection,"SELECT ProcNum,PatNum FROM procedurelog WHERE ProcStatus IN ("+(int)ProcStat.C+","+(int)ProcStat.TP+") AND "+ofFamily+" ORDER BY ProcDate,ProcNum").Select()) {
				JsonObject jsonObjectProcedure=MakeAdjustedProcedure(mySqlConnection,ToNum(dataRow["ProcNum"]),0)!;
				DataRow[] arrayPlans=GetTable(mySqlConnection,"SELECT PayPlanNum,SUM(Principal) AS Principal FROM payplancharge WHERE ChargeType="+(int)PayPlanChargeType.Credit+" AND ProcNum="+ToNum(dataRow["ProcNum"])
					+" GROUP BY PayPlanNum ORDER BY PayPlanNum").Select();
				decimal left=(decimal)jsonObjectProcedure["PatientPortion"]!;
				if(arrayPlans.Length>0 && left>0) {//a plan takes no more than what is left
					left=Math.Max(0,left-arrayPlans.Sum(x => Convert.ToDecimal(x["Principal"],CultureInfo.InvariantCulture)));
				}
				if(GetNums(mySqlConnection,"SELECT PayPlanLinkNum FROM payplanlink WHERE AmountOverride=0 AND LinkType="+(int)PayPlanLinkType.Procedure+" AND FKey="+ToNum(dataRow["ProcNum"])).Any()) {
					left=0;//all of it is on a dynamic plan
				}
				listCharges.Add(new JsonObject { ["Type"]="Procedure",["ProcNum"]=ToNum(dataRow["ProcNum"]),["Date"]=jsonObjectProcedure["ProcDate"]?.DeepClone(),["PatNum"]=ToNum(dataRow["PatNum"]),
					["ProvNum"]=jsonObjectProcedure["ProvNum"]?.DeepClone(),["ClinicNum"]=jsonObjectProcedure["ClinicNum"]?.DeepClone(),["AmountOriginal"]=jsonObjectProcedure["Fee"]!.DeepClone(),
					["AmountAvailable"]=jsonObjectProcedure["Fee"]!.DeepClone(),["LeftAttached"]=left,["Left"]=left,["Splits"]=new JsonArray(),
					["OnPlans"]=ToArray(arrayPlans.Select(x => new JsonObject { ["PayPlanNum"]=ToNum(x["PayPlanNum"]),["Principal"]=Convert.ToDecimal(x["Principal"],CultureInfo.InvariantCulture) })),
					["Procedure"]=new JsonObject { ["ProcStatus"]=jsonObjectProcedure["ProcStatus"]!.DeepClone(),["CodeNum"]=jsonObjectProcedure["CodeNum"]!.DeepClone(),["ToothNum"]=jsonObjectProcedure["ToothNum"]!.DeepClone(),
						["Surf"]=jsonObjectProcedure["Surf"]!.DeepClone(),["Descript"]="",["Fee"]=jsonObjectProcedure["Fee"]!.DeepClone(),["Tax"]=0,["WriteOff"]=0,["WriteOffEst"]=0,["InsPaid"]=0,["InsEst"]=0,
						["Adjusted"]=0,["PatientPaid"]=0,["IsOrthoLinked"]=false } });
			}
			foreach(DataRow dataRow in GetTable(mySqlConnection,"SELECT PatNum,ProvNum,ClinicNum,SplitAmt AS Amount FROM paysplit WHERE ProcNum=0 AND AdjNum=0 AND PayPlanNum=0 AND "+ofFamily
				+" UNION ALL SELECT PatNum,ProvNum,ClinicNum,-AdjAmt FROM adjustment WHERE ProcNum=0 AND AdjAmt<0 AND "+ofFamily).Select())
			{
				decimal amount=Convert.ToDecimal(dataRow["Amount"],CultureInfo.InvariantCulture);
				foreach(JsonObject jsonObject in listCharges.Where(x => (long)x["PatNum"]! ==ToNum(dataRow["PatNum"]) && ((long?)x["ProvNum"]??0)==ToNum(dataRow["ProvNum"]) && ((long?)x["ClinicNum"]??0)==Math.Max(0,ToNum(dataRow["ClinicNum"]))
					&& (string?)x["Procedure"]!["ProcStatus"]=="C"))
				{
					decimal paid=Math.Max(0,Math.Min(amount,(decimal)jsonObject["Left"]!));
					jsonObject["Left"]=(decimal)jsonObject["Left"]!-paid;
					amount-=paid;
				}
			}
			return new JsonObject { ["PatNum"]=patNum,["Scope"]="Family",["IsTransfer"]=isUnattached,["Charges"]=isUnattached ? MakeUnattached(mySqlConnection,patNum,listCharges) : ToArray(listCharges),["SettledLeftOut"]=0,["Credits"]=new JsonArray(),["Unearned"]=new JsonArray(),["ClaimPaysAsTotal"]=new JsonArray(),
				["Problems"]=new JsonArray(),["CanTransfer"]=null,["CanTransferFifo"]=null,["Patients"]=new JsonArray(),["Covers"]=MakePatNums(new[] { patNum }) };
		}
	}
}
