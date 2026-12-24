// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.22 to 4.24): what Database Maintenance changes in payments, splits and payment plans, through the OpenPMS API: the fixes of 13 checks
// (runLedgerMaintenanceCheck), Detach Invalid Payment Plan Payments, and the OK of Conversion Payment Dates. Checks and lists only read, and stay the program's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class LedgerMaintenance {
		private const string LAN="FormDatabaseMaintenance";
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(5);

		///<summary>Whether a check goes to the API: its Fix.</summary>
		public static bool IsRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && LedgerCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words (no patient data). patNum: only this patient, for the checks
		///that take one.</summary>
		public static string Run(string checkName,bool verbose,long patNum=0) {
			JsonObject body=new JsonObject { ["Check"]=checkName,["Mode"]=nameof(DbmMode.Fix) };
			if(patNum>0) {
				body["PatNum"]=patNum;
			}
			if(verbose) {
				body["Verbose"]=true;
			}
			try {
				return LedgerCalls.Save<LedgerMaintenanceCheckResult>(new object(),ApiOperations.RunLedgerMaintenanceCheck,body,timeout:_timeout).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: runLedgerMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g(LAN,"not fixed:")+" "+LedgerCalls.GetUserText(ex)+"\r\n";
			}
		}

		///<summary>Detach Invalid Payment Plan Payments: the program's text of what came off a plan, "" for nothing. Throws ApiException.</summary>
		public static string DetachInvalidPayments() {
			DetachedPlanPayments detachedPlanPayments=LedgerCalls.Save<DetachedPlanPayments>(new object(),ApiOperations.DetachInvalidPayPlanPayments,null,timeout:_timeout).Value!;
			StringBuilder stringBuilder=new StringBuilder();
			AddDetached(stringBuilder,detachedPlanPayments.Splits,Lans.g(LAN,"The following patient payments were detached from insurance payment plans.  It is recommended you verify "
				+"these accounts are correct."),Lans.g(LAN,"attached to insurance payment plan #"));
			AddDetached(stringBuilder,detachedPlanPayments.ClaimProcs,Lans.g(LAN,"The following insurance payments were detached from patient payment plans.  It is recommended you verify "
				+"these accounts are correct."),Lans.g(LAN,"attached to patient payment plan #"));
			return stringBuilder.ToString();
		}

		private static void AddDetached(StringBuilder stringBuilder,List<DetachedPlanPayment> listDetachedPlanPayments,string title,string textPlan) {
			if(listDetachedPlanPayments.Count==0) {
				return;
			}
			stringBuilder.Append(stringBuilder.Length==0 ? "" : "\r\n\r\n").Append(title);
			foreach(DetachedPlanPayment detachedPlanPayment in listDetachedPlanPayments) {
				stringBuilder.Append("\r\n   "+Lans.g(LAN,"Patient #")+" "+detachedPlanPayment.PatNum+" "+Lans.g(LAN,"had a payment amount for")+" "+detachedPlanPayment.Amount.ToString("c")+" "
					+Lans.g(LAN,"on date")+" "+(detachedPlanPayment.Date==null ? DateTime.MinValue : detachedPlanPayment.Date.Value.ToDateTime(TimeOnly.MinValue)).ToShortDateString()+" "
					+textPlan+detachedPlanPayment.PayPlanNum);
			}
		}

		///<summary>Conversion Payment Dates' OK, with the program's text. Throws ApiException.</summary>
		public static string MoveToConversionDate(List<long> listPayNums,DateTime dateConversion) {
			ConversionTransfersMoved conversionTransfersMoved=LedgerCalls.Save<ConversionTransfersMoved>(new object(),ApiOperations.MoveConversionIncomeTransfers,
				new JsonObject { ["DateConversion"]=PaymentSaves.ToDate(dateConversion),["PayNums"]=new JsonArray(listPayNums.Distinct().Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) },
				timeout:_timeout).Value!;
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.AppendLine(Lans.g(LAN,"Income transfers dated on the conversion date")+" "+dateConversion.ToShortDateString()+": "+conversionTransfersMoved.Moved.Count);
			if(conversionTransfersMoved.Skipped.Count>0) {
				stringBuilder.AppendLine(Lans.g(LAN,"Income transfers skipped because they changed since they were listed")+": "+conversionTransfersMoved.Skipped.Count);
			}
			return stringBuilder.ToString();
		}
	}
}
