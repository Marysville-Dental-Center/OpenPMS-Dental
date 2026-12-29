// READS-G10: the answers about insurance payments and deposits (READS-INSPAY), by the rules of the specification and with questions of its own to the database, not the program's.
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
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Deposit=OpenPmsDentalBusiness.Deposit;
using Payment=OpenPmsDentalBusiness.Payment;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		///<summary>So few that the lists of the scratch database come in several answers.</summary>
		private const int ROWS_PAGE=4;

		///<summary>Null: none of these.</summary>
		private JsonObject? AnswerInsPayments(MySqlConnection mySqlConnection,ApiOperation apiOperation,string path,Dictionary<string,string> dictQuery) {
			long GetKey() => long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture);
			return apiOperation==ApiOperations.ListInsurancePayments ? MakeInsPayments(mySqlConnection,dictQuery)
				: apiOperation==ApiOperations.GetClaimPaymentEdit ? MakeInsPayment(mySqlConnection,GetKey(),dictQuery)
				: apiOperation==ApiOperations.ListOutstandingClaims ? MakeOutstanding(mySqlConnection,dictQuery)
				: apiOperation==ApiOperations.GetDepositList ? MakeDeposits(mySqlConnection,dictQuery)
				: apiOperation==ApiOperations.GetDepositWhole ? MakeDeposit(mySqlConnection,GetKey())
				: apiOperation==ApiOperations.GetNewDepositEdit ? MakeNewDeposit(mySqlConnection,dictQuery) : null;
		}

		#region What they have in common
		private static JsonObject MakeGone() {
			return new JsonObject { ["type"]="https://api.example.com/problems/not_found",["title"]="No such object.",["status"]=404,["code"]="not_found",["instance"]="req-reads-3" };
		}

		private static string? ToDateOrNull(object value) {
			return !(value is DateTime dateTime) || dateTime.Year<1880 ? null : ToDate(dateTime);
		}

		///<summary>None also for a number below 0, which earlier versions stored.</summary>
		private static JsonNode? ToClinic(long clinicNum) {
			return ToKey(Math.Max(0,clinicNum));
		}

		private static JsonObject MakePatNums(IEnumerable<long> patNums) {
			return new JsonObject { ["PatNums"]=new JsonArray(patNums.Distinct().OrderBy(x => x).Select(x => (JsonNode?)x).ToArray()) };
		}

		private static string ReadDay(Dictionary<string,string> dictQuery,string name) {
			return "'"+DateTime.ParseExact(dictQuery[name],"yyyy-MM-dd",CultureInfo.InvariantCulture).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"'";
		}

		///<summary>One clinic, or for a user who is limited theirs and none.</summary>
		private string GetClinicCondition(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			return dictQuery.ContainsKey("ClinicNum") ? " AND ClinicNum="+GetList(dictQuery,"ClinicNum").Single() : IsLimited(mySqlConnection) ? " AND (ClinicNum<=0 OR ClinicNum IN "+GetClinics()+")" : "";
		}

		///<summary>The newest of what is older than ItemsBefore, counted back by whole days, in the order given.</summary>
		private static JsonObject MakeNewest(List<(string? date,JsonObject row)> listRows,Dictionary<string,string> dictQuery) {
			string before=dictQuery.TryGetValue("ItemsBefore",out string? text) ? text : "9999-99-99";
			List<(string date,JsonObject row)> listLeft=listRows.Select(x => (x.date??"",x.row)).Where(x => string.CompareOrdinal(x.Item1,before)<0).ToList();
			string dateFrom=listLeft.Select(x => x.date).OrderByDescending(x => x,StringComparer.Ordinal).ElementAtOrDefault(ROWS_PAGE-1)??"";
			List<(string date,JsonObject row)> listPage=listLeft.FindAll(x => string.CompareOrdinal(x.date,dateFrom)>=0);
			return new JsonObject { ["Items"]=ToArray(listPage.Select(x => x.row)),["ItemsNext"]=listPage.Count==listLeft.Count ? null : dateFrom };
		}
		#endregion What they have in common

		#region Insurance payments
		private static JsonObject MakePaymentRow(ClaimPayment claimPayment) {
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<ClaimPayment>(),claimPayment);
			jsonObject["ClinicNum"]=ToClinic(claimPayment.ClinicNum);
			return jsonObject;
		}

		private JsonObject MakeInsPayments(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			HashSet<long> hashSetWithEob=GetNums(mySqlConnection,"SELECT DISTINCT ClaimPaymentNum FROM eobattach").ToHashSet();
			return MakeNewest(GetRows<ClaimPayment>(mySqlConnection,"SELECT * FROM claimpayment WHERE CheckDate BETWEEN "+ReadDay(dictQuery,"DateFrom")+" AND "+ReadDay(dictQuery,"DateTo")
				+GetClinicCondition(mySqlConnection,dictQuery)+(dictQuery.ContainsKey("PayGroup") ? " AND PayGroup="+GetList(dictQuery,"PayGroup").Single() : "")+" ORDER BY CheckDate,ClaimPaymentNum").Select(x => {
					JsonObject jsonObject=MakePaymentRow(x);
					jsonObject["HasEob"]=hashSetWithEob.Contains(x.ClaimPaymentNum);
					return (ToDateOrNull(x.CheckDate),jsonObject);
				}).ToList(),dictQuery);
		}

		///<summary>Without the amount paid. A claim whose patient, plan or carrier is gone is in no list, as in the program.</summary>
		private static Dictionary<long,JsonObject> MakeClaims(MySqlConnection mySqlConnection,string where) {
			return GetTable(mySqlConnection,"SELECT claim.ClaimNum,claim.PatNum,LName,FName,CarrierName,DateService,ProvTreat,claim.ClinicNum,ClaimStatus,ClaimIdentifier,ClaimFee FROM claim JOIN patient USING (PatNum) "
					+"JOIN insplan ON insplan.PlanNum=claim.PlanNum JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum WHERE "+where).Rows.Cast<DataRow>()
				.ToDictionary(x => Convert.ToInt64(x["ClaimNum"],CultureInfo.InvariantCulture),x => new JsonObject { ["ClaimNum"]=Convert.ToInt64(x["ClaimNum"],CultureInfo.InvariantCulture),
					["PatNum"]=Convert.ToInt64(x["PatNum"],CultureInfo.InvariantCulture),["PatName"]=x["LName"]+", "+x["FName"],["CarrierName"]=x["CarrierName"].ToString(),["DateService"]=ToDateOrNull(x["DateService"]),
					["ProvTreat"]=ToKey(Convert.ToInt64(x["ProvTreat"],CultureInfo.InvariantCulture)),["ClinicNum"]=ToClinic(Convert.ToInt64(x["ClinicNum"],CultureInfo.InvariantCulture)),
					["ClaimStatus"]=x["ClaimStatus"].ToString(),["ClaimIdentifier"]=x["ClaimIdentifier"].ToString(),["FeeBilled"]=Convert.ToDecimal(x["ClaimFee"],CultureInfo.InvariantCulture) });
		}

		private static JsonObject MakeInsPayment(MySqlConnection mySqlConnection,long claimPaymentNum,Dictionary<string,string> dictQuery) {
			ClaimPayment? claimPayment=GetRows<ClaimPayment>(mySqlConnection,"SELECT * FROM claimpayment WHERE ClaimPaymentNum="+claimPaymentNum).FirstOrDefault();
			if(claimPayment==null) {
				return MakeGone();
			}
			List<ClaimProc> listClaimProcs=GetRows<ClaimProc>(mySqlConnection,"SELECT * FROM claimproc WHERE ClaimPaymentNum="+claimPaymentNum+" ORDER BY PaymentRow,ClaimNum,ClaimProcNum");
			Dictionary<long,JsonObject> dictClaims=MakeClaims(mySqlConnection,"ClaimNum IN ("+Join(listClaimProcs.Select(x => x.ClaimNum).Distinct())+")");
			List<JsonObject> listClaims=new List<JsonObject>();
			foreach(IGrouping<long,ClaimProc> grouping in listClaimProcs.GroupBy(x => x.ClaimNum).Where(x => dictClaims.ContainsKey(x.Key))) {
				dictClaims[grouping.Key]["InsPayAmt"]=(decimal)grouping.Sum(x => x.InsPayAmt);
				dictClaims[grouping.Key]["PaymentRow"]=listClaims.Count+1;
				listClaims.Add(dictClaims[grouping.Key]);
			}
			JsonObject jsonObjectPayment=MakePaymentRow(claimPayment);
			jsonObjectPayment["ETag"]="\"payment-"+claimPaymentNum+"\"";
			Deposit? deposit=claimPayment.DepositNum==0 ? null : GetRows<Deposit>(mySqlConnection,"SELECT * FROM deposit WHERE DepositNum="+claimPayment.DepositNum).FirstOrDefault();
			JsonObject? jsonObjectDeposit=null;
			if(deposit!=null) {
				bool isAuto=GetTable(mySqlConnection,"SELECT ValueString FROM preference WHERE PrefName='ShowAutoDeposit'").Rows[0][0].ToString()=="1"
					&& GetNums(mySqlConnection,"SELECT ClaimPaymentNum FROM claimpayment WHERE DepositNum="+deposit.DepositNum).Count==1
					&& GetNums(mySqlConnection,"SELECT PayNum FROM payment WHERE DepositNum="+deposit.DepositNum+" UNION ALL SELECT TransactionNum FROM transaction WHERE DepositNum="+deposit.DepositNum).Count==0;
				jsonObjectDeposit=new JsonObject { ["DepositNum"]=deposit.DepositNum,["DateDeposit"]=ToDateOrNull(deposit.DateDeposit),["DepositAccountNum"]=ToKey(deposit.DepositAccountNum),
					["Amount"]=(decimal)deposit.Amount,["Batch"]=deposit.Batch,["IsAuto"]=isAuto };
			}
			JsonObject jsonObject=new JsonObject { ["ClaimPaymentNum"]=claimPaymentNum,["ClaimPayment"]=jsonObjectPayment,
				["HasEob"]=GetNums(mySqlConnection,"SELECT EobAttachNum FROM eobattach WHERE ClaimPaymentNum="+claimPaymentNum).Count>0,["Deposit"]=jsonObjectDeposit,
				["TotalAttached"]=listClaims.Sum(x => (decimal)x["InsPayAmt"]!),["Covers"]=MakePatNums(listClaims.Select(x => (long)x["PatNum"]!)) };
			if(dictQuery.TryGetValue("Parts",out string? parts) && parts=="SecondaryClaims") {
				string claimNums=Join(listClaims.Select(x => (long)x["ClaimNum"]!));
				jsonObject["SecondaryClaims"]=ToArray(GetTable(mySqlConnection,"SELECT DISTINCT further.PatNum,further.ProcDate,LName,FName FROM claimproc paid JOIN claimproc further ON further.ProcNum=paid.ProcNum "
						+"JOIN claim ON claim.ClaimNum=further.ClaimNum AND claim.ClaimType='S' JOIN patient ON patient.PatNum=further.PatNum WHERE paid.ProcNum!=0 AND paid.ClaimNum IN ("+claimNums+") AND further.ClaimNum NOT IN ("
						+claimNums+") ORDER BY further.PatNum,further.ProcDate").Rows.Cast<DataRow>()
					.Select(x => new JsonObject { ["PatNum"]=Convert.ToInt64(x["PatNum"],CultureInfo.InvariantCulture),["PatName"]=x["LName"]+", "+x["FName"],["ProcDate"]=ToDateOrNull(x["ProcDate"]) }));
			}
			jsonObject["Claims"]=ToArray(listClaims);
			return jsonObject;
		}

		///<summary>Sent and on no payment; with an amount that is on none; and received ones on none with a row received on or after the preference's day.</summary>
		private JsonObject MakeOutstanding(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			int days=int.Parse(GetTable(mySqlConnection,"SELECT ValueString FROM preference WHERE PrefName='ClaimPaymentNoShowZeroDate'").Rows[0][0].ToString()!,CultureInfo.InvariantCulture);
			string carrierName=dictQuery.TryGetValue("CarrierName",out string? value) ? value : "";
			Dictionary<long,JsonObject> dictClaims=MakeClaims(mySqlConnection,"ClaimType!='PreAuth' AND ClaimStatus IN ('S','R')"
				+(IsLimited(mySqlConnection) ? " AND (claim.ClinicNum<=0 OR claim.ClinicNum IN "+GetClinics()+")" : ""));
			ILookup<long,ClaimProc> lookupClaimProcs=GetRows<ClaimProc>(mySqlConnection,"SELECT * FROM claimproc WHERE IsTransfer=0 AND ClaimNum IN ("+Join(dictClaims.Keys)+")").ToLookup(x => x.ClaimNum);
			List<JsonObject> listClaims=new List<JsonObject>();
			foreach((long claimNum,JsonObject jsonObjectClaim) in dictClaims) {
				bool isSent=(string)jsonObjectClaim["ClaimStatus"]! =="S";
				List<ClaimProc> listCounted=lookupClaimProcs[claimNum].Where(x => isSent || x.InsPayAmt!=0 || (days>=0 && x.DateCP>=DateTime.Today.AddDays(-days))).ToList();
				bool isOnNone=listCounted.Count>0 && listCounted.TrueForAll(x => x.ClaimPaymentNum==0) && (isSent || days>=0);
				if((isOnNone || listCounted.Exists(x => x.ClaimPaymentNum==0 && x.InsPayAmt!=0)) && ((string)jsonObjectClaim["CarrierName"]!).Contains(carrierName,StringComparison.OrdinalIgnoreCase)) {
					jsonObjectClaim["InsPayAmt"]=(decimal)listCounted.Sum(x => x.InsPayAmt);
					listClaims.Add(jsonObjectClaim);
				}
			}
			JsonObject jsonObject=MakeNewest(listClaims.OrderByDescending(x => ((string)x["CarrierName"]!).StartsWith(carrierName,StringComparison.OrdinalIgnoreCase)).ThenBy(x => (string)x["CarrierName"]!)
				.ThenBy(x => (string)x["PatName"]!).ThenBy(x => (long)x["ClaimNum"]!).Select(x => ((string?)x["DateService"],x)).ToList(),dictQuery);
			jsonObject["Covers"]=MakePatNums(jsonObject["Items"]!.AsArray().Select(x => (long)x!["PatNum"]!));
			return jsonObject;
		}
		#endregion Insurance payments

		#region Deposits
		private JsonObject MakeDeposits(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			ILookup<long,long> lookupClinicNums=GetTable(mySqlConnection,"SELECT DepositNum,ClinicNum FROM payment WHERE DepositNum!=0 UNION SELECT DepositNum,ClinicNum FROM claimpayment WHERE DepositNum!=0").Rows.Cast<DataRow>()
				.Select(x => (depositNum:Convert.ToInt64(x[0],CultureInfo.InvariantCulture),clinicNum:Math.Max(0,Convert.ToInt64(x[1],CultureInfo.InvariantCulture)))).Distinct().OrderBy(x => x.clinicNum)
				.ToLookup(x => x.depositNum,x => x.clinicNum);
			HashSet<long>? hashSetClinicNums=dictQuery.ContainsKey("ClinicNums") ? GetList(dictQuery,"ClinicNums").ToHashSet() : IsLimited(mySqlConnection) ? GetNums(mySqlConnection,"SELECT 0 UNION "+GetClinics()).ToHashSet() : null;
			Dictionary<long,long> dictTransactions=GetTable(mySqlConnection,"SELECT DepositNum,MIN(TransactionNum) FROM transaction WHERE DepositNum!=0 GROUP BY DepositNum").Rows.Cast<DataRow>()
				.ToDictionary(x => Convert.ToInt64(x[0],CultureInfo.InvariantCulture),x => Convert.ToInt64(x[1],CultureInfo.InvariantCulture));
			List<(string?,JsonObject)> listRows=new List<(string?,JsonObject)>();
			foreach(Deposit deposit in GetRows<Deposit>(mySqlConnection,"SELECT * FROM deposit ORDER BY DateDeposit,DepositNum")) {
				List<long> listClinicNums=lookupClinicNums[deposit.DepositNum].ToList();
				bool hasTransaction=dictTransactions.TryGetValue(deposit.DepositNum,out long transactionNum);
				if((hasTransaction && dictQuery.ContainsKey("Unattached")) || (hashSetClinicNums!=null && listClinicNums.Count>0 && !hashSetClinicNums.Overlaps(listClinicNums))) {
					continue;
				}
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Deposit>(),deposit);
				jsonObject["ClinicNums"]=new JsonArray(listClinicNums.Select(x => (JsonNode?)x).ToArray());
				jsonObject["TransactionNum"]=ToKey(transactionNum);
				jsonObject["IsDraft"]=false;
				listRows.Add((ToDateOrNull(deposit.DateDeposit),jsonObject));
			}
			return MakeNewest(listRows,dictQuery);
		}

		///<summary>where: of both tables, whose payments have DepositNum, PayType and ClinicNum.</summary>
		private static JsonObject MakePayments(MySqlConnection mySqlConnection,string wherePayments,string whereClaimPayments) {
			List<Payment> listPayments=GetRows<Payment>(mySqlConnection,"SELECT * FROM payment WHERE "+wherePayments+" ORDER BY PayDate,PayNum");
			DataTable tablePatients=GetTable(mySqlConnection,"SELECT PatNum,LName,FName,MiddleI,Preferred FROM patient WHERE PatNum IN ("+Join(listPayments.Select(x => x.PatNum).Distinct())+") ORDER BY PatNum");
			return new JsonObject {
				["Payments"]=ToArray(listPayments.Select(x => new JsonObject { ["PayNum"]=x.PayNum,["PayAmt"]=(decimal)x.PayAmt,["PatNum"]=x.PatNum,["PayDate"]=ToDateOrNull(x.PayDate),["PayType"]=x.PayType,
					["CheckNum"]=x.CheckNum,["BankBranch"]=x.BankBranch,["ClinicNum"]=ToClinic(x.ClinicNum) })),
				["ClaimPayments"]=ToArray(GetRows<ClaimPayment>(mySqlConnection,"SELECT * FROM claimpayment WHERE "+whereClaimPayments+" ORDER BY CheckDate,ClaimPaymentNum").Select(x => new JsonObject {
					["ClaimPaymentNum"]=x.ClaimPaymentNum,["CheckAmt"]=(decimal)x.CheckAmt,["CheckDate"]=ToDateOrNull(x.CheckDate),["CarrierName"]=x.CarrierName,["PayType"]=x.PayType,["CheckNum"]=x.CheckNum,
					["BankBranch"]=x.BankBranch,["ClinicNum"]=ToClinic(x.ClinicNum) })),
				["People"]=ToArray(tablePatients.Rows.Cast<DataRow>().Select(x => new JsonObject { ["PatNum"]=Convert.ToInt64(x["PatNum"],CultureInfo.InvariantCulture),["LName"]=x["LName"].ToString(),
					["FName"]=x["FName"].ToString(),["MiddleI"]=x["MiddleI"].ToString(),["Preferred"]=x["Preferred"].ToString() })),
				["Covers"]=MakePatNums(listPayments.Select(x => x.PatNum)),
			};
		}

		private static JsonObject MakeDeposit(MySqlConnection mySqlConnection,long depositNum) {
			Deposit? deposit=GetRows<Deposit>(mySqlConnection,"SELECT * FROM deposit WHERE DepositNum="+depositNum).FirstOrDefault();
			if(deposit==null) {
				return MakeGone();
			}
			JsonObject jsonObject=MakePayments(mySqlConnection,"DepositNum="+depositNum,"DepositNum="+depositNum);
			List<long> listTransactionNums=GetNums(mySqlConnection,"SELECT TransactionNum FROM transaction WHERE DepositNum="+depositNum);
			DataRow? dataRow=GetTable(mySqlConnection,"SELECT AccountNum,DateDisplayed,DebitAmt FROM journalentry JOIN account USING (AccountNum) WHERE AcctType="+(int)AccountType.Asset+" AND TransactionNum IN ("+Join(listTransactionNums)
				+") ORDER BY JournalEntryNum LIMIT 1").Rows.Cast<DataRow>().FirstOrDefault();
			jsonObject["Deposit"]=ApiRowValues.ToJson(ApiRowTables.Get<Deposit>(),deposit);
			jsonObject["IsDraft"]=false;
			jsonObject["TransactionNum"]=ToKey(listTransactionNums.FirstOrDefault());
			jsonObject["AccountNum"]=dataRow==null ? null : ToKey(Convert.ToInt64(dataRow["AccountNum"],CultureInfo.InvariantCulture));
			jsonObject["AccountingDate"]=dataRow==null ? null : ToDateOrNull(dataRow["DateDisplayed"]);
			jsonObject["AccountingAmt"]=dataRow==null ? null : JsonValue.Create(Convert.ToDecimal(dataRow["DebitAmt"],CultureInfo.InvariantCulture));
			jsonObject["DeleteRefusal"]=null;
			return jsonObject;
		}

		private JsonObject MakeNewDeposit(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			string GetWhere(string columnDate,string parameterTypes) => "DepositNum=0 AND "+columnDate+">="+ReadDay(dictQuery,"DateFrom")+GetClinicCondition(mySqlConnection,dictQuery)
				+" AND PayType IN (SELECT DefNum FROM definition WHERE ItemValue=''"+(dictQuery.ContainsKey(parameterTypes) ? " AND DefNum IN ("+Join(GetList(dictQuery,parameterTypes))+")" : "")+")";
			JsonObject jsonObject=MakePayments(mySqlConnection,GetWhere("PayDate","PayTypes"),GetWhere("CheckDate","InsPayTypes")+" AND IsPartial=0 AND CheckAmt!=0");
			jsonObject["BankAccountInfo"]="Example Bank 555";
			return jsonObject;
		}
		#endregion Deposits
	}
}
