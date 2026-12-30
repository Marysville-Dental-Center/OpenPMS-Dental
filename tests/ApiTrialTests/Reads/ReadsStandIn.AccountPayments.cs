// READS-G10: the answers of the Account's payment windows (READS-PAYMENTS), by the rules of the specification and with questions of its own to the database, not the program's.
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
using Adjustment=OpenPmsDentalBusiness.Adjustment;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		///<summary>Null: none of these.</summary>
		private JsonObject? AnswerAccountPayments(MySqlConnection mySqlConnection,ApiOperation apiOperation,string path,Dictionary<string,string> dictQuery) {
			long GetNum(string name) => dictQuery.TryGetValue(name,out string? value) ? long.Parse(value,CultureInfo.InvariantCulture) : 0;
			return apiOperation==ApiOperations.GetAdjustmentEdit ? MakeAdjustment(mySqlConnection,long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture),0,GetNum("ProcNum"))
				: apiOperation==ApiOperations.GetNewAdjustmentEdit ? MakeAdjustment(mySqlConnection,0,GetNum("PatNum"),GetNum("ProcNum"))
				: apiOperation==ApiOperations.ListRecurringChargeHistory ? MakeRecurringHistory(mySqlConnection,dictQuery) : null;
		}

		private static decimal GetSum(MySqlConnection mySqlConnection,string command) {
			object value=GetTable(mySqlConnection,command).Rows[0][0];
			return value==DBNull.Value ? 0 : Math.Round(Convert.ToDecimal(value,CultureInfo.InvariantCulture),2);
		}

		private static long ToNum(object value) {
			return Convert.ToInt64(value,CultureInfo.InvariantCulture);
		}

		///<summary>Of the super family of patNum: nobody when patNum is in none, and nobody who is deleted.</summary>
		private static string GetIsInSuperFamily(long patNum) {
			return "(PatStatus!="+(int)PatientStatus.Deleted+" AND SuperFamily!=0 AND SuperFamily=(SELECT s.SuperFamily FROM patient s WHERE s.PatNum="+patNum+")) AS IsInSuperFamily";
		}

		#region Edit Adjustment
		private static JsonObject MakeAdjustment(MySqlConnection mySqlConnection,long adjNum,long patNum,long procNum) {
			JsonObject? jsonObjectAdjustment=null;
			if(adjNum!=0) {
				Adjustment? adjustment=GetRows<Adjustment>(mySqlConnection,"SELECT * FROM adjustment WHERE AdjNum="+adjNum).FirstOrDefault();
				if(adjustment==null) {
					return MakeGone();
				}
				patNum=adjustment.PatNum;
				procNum=procNum==0 ? adjustment.ProcNum : procNum;
				jsonObjectAdjustment=ApiRowValues.ToJson(ApiRowTables.Get<Adjustment>(),adjustment);
				jsonObjectAdjustment["ClinicNum"]=ToClinic(adjustment.ClinicNum);
			}
			DataRow[] arrayPatients=GetTable(mySqlConnection,"SELECT PatNum,LName,FName,MiddleI,Preferred,Guarantor,PriProv,ClinicNum,PatStatus,"+GetIsInSuperFamily(patNum)+" FROM patient WHERE PatNum="+patNum
				+" OR PatNum=(SELECT Guarantor FROM patient p WHERE p.PatNum="+patNum+") ORDER BY PatNum").Select();
			return new JsonObject { ["PatNum"]=patNum,["Adjustment"]=jsonObjectAdjustment,["RowETag"]=adjNum==0 ? null : "\"sample\"",["Procedure"]=MakeAdjustedProcedure(mySqlConnection,procNum,adjNum),
				["Splits"]=ToArray(GetTable(mySqlConnection,"SELECT SplitNum,PayNum,PayDate,ProvNum,SplitAmt FROM paysplit INNER JOIN payment USING (PayNum) WHERE AdjNum="+adjNum+" AND AdjNum!=0 ORDER BY SplitNum").Select()
					.Select(x => new JsonObject { ["SplitNum"]=ToNum(x["SplitNum"]),["PayNum"]=ToNum(x["PayNum"]),["DatePay"]=ToDateOrNull(x["PayDate"]),["ProvNum"]=ToKey(ToNum(x["ProvNum"])),
						["Amount"]=Convert.ToDecimal(x["SplitAmt"],CultureInfo.InvariantCulture) })),
				["PayPlanNums"]=new JsonArray(GetNums(mySqlConnection,"SELECT DISTINCT PayPlanNum FROM payplanlink WHERE LinkType="+(int)PayPlanLinkType.Adjustment+" AND FKey="+adjNum+" AND FKey!=0").Select(x => (JsonNode?)x).ToArray()),
				["IsGuarantorInCollections"]=false,//the program link of the agency is off here
				["Patients"]=ToArray(arrayPatients.Select(x => new JsonObject { ["PatNum"]=ToNum(x["PatNum"]),["LName"]=(string)x["LName"],["FName"]=(string)x["FName"],["MiddleI"]=(string)x["MiddleI"],
					["Preferred"]=(string)x["Preferred"],["Guarantor"]=ToNum(x["Guarantor"]),["PriProv"]=ToKey(ToNum(x["PriProv"])),["ClinicNum"]=ToClinic(ToNum(x["ClinicNum"])),
					["PatStatus"]=((PatientStatus)ToNum(x["PatStatus"])).ToString(),["IsInFamily"]=true,["IsInSuperFamily"]=ToNum(x["IsInSuperFamily"])!=0,["IsMerged"]=false })),
				["Covers"]=MakePatNums(new[] { patNum }) };
		}

		///<summary>What is not received counts by its estimates, what was received by what came. An estimate that was never sent counts in the patient's portion alone, a pre-authorization nowhere.</summary>
		private static JsonObject? MakeAdjustedProcedure(MySqlConnection mySqlConnection,long procNum,long adjNum) {
			DataRow? dataRow=GetTable(mySqlConnection,"SELECT PatNum,ProcDate,ProcStatus,ProvNum,ClinicNum,CodeNum,ToothNum,Surf,ProcFee*GREATEST(1,UnitQty+BaseUnits) AS Fee FROM procedurelog WHERE ProcNum="+procNum).Select().FirstOrDefault();
			if(dataRow==null) {
				return null;
			}
			decimal GetOfInsurance(string amount,string statusIs,params ClaimProcStatus[] arrayStatuses) => GetSum(mySqlConnection,"SELECT SUM("+amount+") FROM claimproc WHERE ProcNum="+procNum+" AND PatNum="+ToNum(dataRow["PatNum"])
				+" AND Status "+statusIs+" ("+Join(arrayStatuses.Select(x => (long)x))+")");
			ClaimProcStatus[] arrayNotSent={ ClaimProcStatus.Preauth,ClaimProcStatus.CapEstimate,ClaimProcStatus.CapComplete,ClaimProcStatus.Estimate,ClaimProcStatus.InsHist };
			ClaimProcStatus[] arrayExpected={ ClaimProcStatus.NotReceived,ClaimProcStatus.Estimate,ClaimProcStatus.CapEstimate,ClaimProcStatus.InsHist };
			ClaimProcStatus[] arrayPaid={ ClaimProcStatus.Received,ClaimProcStatus.Supplemental,ClaimProcStatus.CapComplete,ClaimProcStatus.CapClaim };
			decimal fee=Convert.ToDecimal(dataRow["Fee"],CultureInfo.InvariantCulture);
			decimal ofInsurance=GetOfInsurance("InsPayAmt+WriteOff","IN",arrayPaid)+GetOfInsurance("InsPayEst+IF(WriteOffEstOverride!=-1,WriteOffEstOverride,IF(WriteOffEst!=-1,WriteOffEst,0))","IN",arrayExpected);
			decimal adjusted=GetSum(mySqlConnection,"SELECT SUM(AdjAmt) FROM adjustment WHERE ProcNum="+procNum+" AND AdjNum!="+adjNum);
			decimal paid=GetSum(mySqlConnection,"SELECT SUM(SplitAmt) FROM paysplit WHERE ProcNum="+procNum);
			return new JsonObject { ["ProcNum"]=procNum,["ProcDate"]=ToDateOrNull(dataRow["ProcDate"]),["ProcStatus"]=((ProcStat)ToNum(dataRow["ProcStatus"])).ToString(),["ProvNum"]=ToKey(ToNum(dataRow["ProvNum"])),
				["ClinicNum"]=ToClinic(ToNum(dataRow["ClinicNum"])),["CodeNum"]=ToNum(dataRow["CodeNum"]),["ToothNum"]=dataRow["ToothNum"] as string??"",["Surf"]=dataRow["Surf"] as string??"",["Fee"]=fee,
				["WriteOff"]=GetOfInsurance("WriteOff","NOT IN",arrayNotSent),["InsPaid"]=GetOfInsurance("InsPayAmt","NOT IN",arrayNotSent),["InsEst"]=GetOfInsurance("InsPayEst","IN",ClaimProcStatus.NotReceived),
				["Adjusted"]=adjusted,["PatientPaid"]=paid,["PatientPortion"]=Math.Round(fee-ofInsurance+adjusted,2)-paid };
		}
		#endregion Edit Adjustment

		#region Recurring Charges History
		private JsonObject MakeRecurringHistory(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			string where="DateTimeCharge>="+ReadDay(dictQuery,"DateFrom")+" AND DateTimeCharge<"+ReadDay(dictQuery,"DateTo")+" + INTERVAL 1 DAY"
				+(dictQuery.ContainsKey("ClinicNums") ? " AND GREATEST(recurringcharge.ClinicNum,0) IN ("+Join(GetList(dictQuery,"ClinicNums"))+")" : "")
				+(IsLimited(mySqlConnection) ? " AND (recurringcharge.ClinicNum<=0 OR recurringcharge.ClinicNum IN "+GetClinics()+")" : "");
			DataRow[] arrayRows=GetTable(mySqlConnection,"SELECT recurringcharge.*,patient.PatNum AS PatNumThere,LName,FName,MiddleI,Preferred,payment.PayNum AS PayNumThere FROM recurringcharge "
				+"LEFT JOIN patient ON patient.PatNum=recurringcharge.PatNum LEFT JOIN payment ON payment.PayNum=recurringcharge.PayNum WHERE "+where+" ORDER BY DateTimeCharge,RecurringChargeNum").Select();
			int offset=dictQuery.TryGetValue("Offset",out string? text) ? int.Parse(text,CultureInfo.InvariantCulture) : 0;
			DataRow[] arrayRowsPage=arrayRows.Skip(offset).Take(ROWS_PAGE).ToArray();
			decimal ToMoney(object value) => Convert.ToDecimal(value,CultureInfo.InvariantCulture);
			return new JsonObject { ["Items"]=ToArray(arrayRowsPage.Select(x => new JsonObject { ["RecurringChargeNum"]=ToNum(x["RecurringChargeNum"]),["CreditCardNum"]=ToNum(x["CreditCardNum"]),["PatNum"]=ToNum(x["PatNum"]),
					["PatientName"]=x["PatNumThere"]==DBNull.Value ? null : new JsonObject { ["LName"]=(string)x["LName"],["FName"]=(string)x["FName"],["MiddleI"]=(string)x["MiddleI"],["Preferred"]=(string)x["Preferred"] },
					["ClinicNum"]=Math.Max(0,ToNum(x["ClinicNum"])),["DateTimeCharge"]=new DateTimeOffset((DateTime)x["DateTimeCharge"]).ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture),
					["ChargeStatus"]=((RecurringChargeStatus)ToNum(x["ChargeStatus"])).ToString(),["InDoubt"]=false,["UserNum"]=ToKey(ToNum(x["UserNum"])),["FamBal"]=ToMoney(x["FamBal"]),["PayPlanDue"]=ToMoney(x["PayPlanDue"]),
					["TotalDue"]=ToMoney(x["TotalDue"]),["RepeatAmt"]=ToMoney(x["RepeatAmt"]),["ChargeAmt"]=ToMoney(x["ChargeAmt"]),["PayNum"]=ToKey(ToNum(x["PayNum"])),["PaymentExists"]=x["PayNumThere"]!=DBNull.Value,
					["ErrorMsg"]=(string)x["ErrorMsg"] })),
				["Count"]=arrayRows.Length,["Offset"]=offset,["Next"]=offset+arrayRowsPage.Length<arrayRows.Length ? "/api/v1/workflow/billingcharges/RecurringChargeHistory?Offset="+(offset+arrayRowsPage.Length) : null,
				["ServerDateTime"]="2026-12-01T00:00:00Z",["Covers"]=MakePatNums(arrayRowsPage.Select(x => ToNum(x["PatNum"]))) };
		}
		#endregion Recurring Charges History
	}
}
