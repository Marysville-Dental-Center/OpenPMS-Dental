// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.24 and 4.28): repeating charges through the OpenPMS API: one added or changed with the patient's billing day, deleted, posted by hand now, and Edit
// Multiple Repeating Charges; and a pending recurring charge that is deleted. The API writes the charge, the billing day, the commlogs and the security log; what a charge posts is its
// RepeatingCharges run's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using RepeatCharge=OpenPmsDentalBusiness.RepeatCharge;

	public static class RepeatChargeSaves {
		///<summary>What a refusal calls what someone else changed.</summary>
		public const string What="repeating charge";
		public const string CodeStartAfterStop="start_after_stop";
		private const string CodeNotPending="not_pending";

		///<summary>Repeating Charge's OK. repeatChargeOld: as the window read it, null for a new one. billingCycleDay: the patient's, null to leave it to the API: a new charge of a patient without an
		///active one sets it to the day it starts. The charge gets its number and what is stored.</summary>
		public static void Save(RepeatCharge repeatCharge,RepeatCharge? repeatChargeOld,int? billingCycleDay,IEnumerable<string> listAnswered,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=new JsonObject();
			if(repeatChargeOld!=null) {
				body["RepeatChargeNum"]=repeatChargeOld.RepeatChargeNum;
			}
			body["PatNum"]=repeatCharge.PatNum;
			body["ProcCode"]=repeatCharge.ProcCode;
			body["ChargeAmt"]=PaymentSaves.ToMoney(repeatCharge.ChargeAmt);
			body["DateStart"]=PaymentSaves.ToDate(repeatCharge.DateStart);
			body["DateStop"]=repeatCharge.DateStop.Year<1880 ? null : PaymentSaves.ToDate(repeatCharge.DateStop);
			body["Frequency"]=repeatCharge.Frequency.ToString();
			body["Note"]=VendorDirect.CardNote.WithoutCardNumbers(repeatCharge.Note,null);
			body["CopyNoteToProc"]=repeatCharge.CopyNoteToProc;
			body["CreatesClaim"]=repeatCharge.CreatesClaim;
			body["IsEnabled"]=repeatCharge.IsEnabled;
			body["UsePrepay"]=repeatCharge.UsePrepay;
			body["UnearnedTypes"]=ToTypes(repeatCharge.UnearnedTypes);
			if(billingCycleDay!=null) {
				body["BillingCycleDay"]=billingCycleDay.Value;
			}
			if(PrefC.GetBoolSilent(PrefName.DistributorKey,false)) {//only a distributor's database has these; anywhere else the API refuses them
				if(Regex.IsMatch(repeatCharge.ProcCode??"","^Z[0-9]{3,}$",RegexOptions.CultureInvariant)) {
					body["Npi"]=repeatCharge.Npi??"";
					body["ErxAccountId"]=repeatCharge.ErxAccountId??"";
					body["ProviderName"]=repeatCharge.ProviderName??"";
				}
				if(repeatCharge.ChargeAmtAlt>=0) {//-1 is none
					body["ChargeAmtAlt"]=PaymentSaves.ToMoney(repeatCharge.ChargeAmtAlt);
				}
			}
			foreach(string code in listAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
			ApiOperation apiOperation=ApiOperations.SaveRepeatCharge;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(repeatCharge,apiOperation,body,funcAsk,null,repeatChargeOld==null ? (Func<string>?)null
				: () => LedgerCalls.CheckUnchanged(apiOperation,ApiOperations.GetRepeatCharge,LedgerCalls.Path("RepeatChargeNum",repeatChargeOld.RepeatChargeNum),repeatCharge,repeatChargeOld,What),
				isCreating:repeatChargeOld==null,what:What,entry:repeatChargeOld==null ? EnteredAgain.ForRepeatCharge(repeatCharge) : null,
				funcIsThere:repeatChargeOld==null ? x => IsThere(apiOperation,LedgerCalls.ToRow<RepeatCharge>(x,apiOperation)) : (Func<JsonObject,bool>?)null).Value!;
			LedgerCalls.TakeStored(repeatCharge,LedgerCalls.ToRow<RepeatCharge>(jsonObject,apiOperation));
		}

		private static bool IsThere(ApiOperation apiOperation,RepeatCharge repeatCharge) {
			ApiOperation apiOperationRead=ApiOperations.GetRepeatCharge;
			return LedgerCalls.IsThere(apiOperation,repeatCharge,
				() => LedgerCalls.ToRow<RepeatCharge>(LedgerCalls.Read<JsonObject>(apiOperationRead,LedgerCalls.Path("RepeatChargeNum",repeatCharge.RepeatChargeNum)).Value,apiOperationRead),
				x => new object?[] { x.PatNum,x.ProcCode??"",PaymentSaves.ToMoney(x.ChargeAmt).ToJsonString(),x.DateStart.Date,x.DateStop.Date },
				x => string.Join(", ",x.ProcCode??"",x.ChargeAmt.ToStringNetFx("c"),x.DateStart.ToShortDateString()+(x.DateStop.Year<1880 ? "" : " - "+x.DateStop.ToShortDateString())));
		}

		///<summary>RepeatCharges.Insert: a charge without a window.</summary>
		public static long Insert(RepeatCharge repeatCharge,Func<ApiQuestion,string?>? funcAsk=null) {
			Save(repeatCharge,null,null,Array.Empty<string>(),funcAsk);
			return repeatCharge.RepeatChargeNum;
		}

		///<summary>The program keeps the types as text with commas; the API takes a list, and none means every type for both.</summary>
		private static JsonArray ToTypes(string? unearnedTypes) {
			return new JsonArray((unearnedTypes??"").Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries)
				.Select(x => long.TryParse(x.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out long defNum) ? defNum : 0).Where(x => x!=0)
				.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}

		public static void Delete(RepeatCharge repeatCharge,RepeatCharge repeatChargeOld) {
			Dictionary<string,long> pathValues=LedgerCalls.Path("RepeatChargeNum",repeatChargeOld.RepeatChargeNum);
			LedgerCalls.Delete(repeatCharge,ApiOperations.DeleteRepeatCharge,pathValues,
				() => LedgerCalls.CheckUnchanged(ApiOperations.DeleteRepeatCharge,ApiOperations.GetRepeatCharge,pathValues,repeatChargeOld,repeatChargeOld,What),What);
		}

		///<summary>Add Manual: one completed procedure of today, with the family's prepayments moved onto it when the charge uses them. repeatCharge: the charge as the window shows it, which is not
		///saved by this. saved: the window.</summary>
		public static void AddNow(object saved,RepeatCharge repeatCharge,Func<ApiQuestion,string?>? funcAsk) {
			LedgerCalls.Save<RepeatChargeAdded>(saved,ApiOperations.AddRepeatChargeNow,new JsonObject { ["ChargeAmt"]=PaymentSaves.ToMoney(repeatCharge.ChargeAmt),["Note"]=VendorDirect.CardNote.WithoutCardNumbers(repeatCharge.Note,null),
				["CopyNoteToProc"]=repeatCharge.CopyNoteToProc,["UsePrepay"]=repeatCharge.UsePrepay,["UnearnedTypes"]=ToTypes(repeatCharge.UnearnedTypes) },funcAsk,
				LedgerCalls.Path("RepeatChargeNum",repeatCharge.RepeatChargeNum),isCreating:true,what:What,entry:EnteredAgain.ForChargeNow(repeatCharge),
				funcIsThere:x => (string?)LedgerCalls.Read<JsonObject>(ApiOperations.GetProcedure,LedgerCalls.Path("ProcNum",x.ProcNum)).Value!["ProcStatus"]!=nameof(ProcStat.D));
		}

		///<summary>Edit Multiple Repeating Charges: every charge of the code with the old amount gets the new one, with a commlog and a log line each. isEnabled: null for both kinds. Returns the
		///charges that were changed.</summary>
		public static HashSet<long> ChangeAmounts(object saved,string procCode,double chargeAmt,double chargeAmtNew,long patNumSuperFamilyHead,DateTime dateStartFrom,bool? isEnabled) {
			JsonObject body=ToAmounts(procCode,chargeAmt,chargeAmtNew,patNumSuperFamilyHead,dateStartFrom,isEnabled);
			return new HashSet<long>(LedgerCalls.Save<RepeatChargeAmountsChanged>(saved,ApiOperations.UpdateRepeatChargeAmounts,body,what:What).Value!.Changed.Select(x => x.RepeatChargeNum));
		}

		///<summary>The charges that ChangeAmounts would change now, with their patients; nothing is written.</summary>
		public static List<RepeatChargeAmountsChangedChangedItem> PreviewAmounts(string procCode,double chargeAmt,double chargeAmtNew,long patNumSuperFamilyHead,DateTime dateStartFrom,bool? isEnabled) {
			JsonObject body=ToAmounts(procCode,chargeAmt,chargeAmtNew,patNumSuperFamilyHead,dateStartFrom,isEnabled);
			body["PreviewOnly"]=true;
			ApiOperation apiOperation=ApiOperations.UpdateRepeatChargeAmounts;
			List<RepeatChargeAmountsChangedChangedItem> listItems=LedgerCalls.Save<RepeatChargeAmountsChanged>(new object(),apiOperation,body,what:What).Value!.Changed;
			return listItems.All(x => x.PatientName!=null) ? listItems : throw Rows.ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(RepeatChargeAmountsChangedChangedItem.PatientName));
		}

		private static JsonObject ToAmounts(string procCode,double chargeAmt,double chargeAmtNew,long patNumSuperFamilyHead,DateTime dateStartFrom,bool? isEnabled) {
			return new JsonObject { ["ProcCode"]=procCode,["ChargeAmt"]=PaymentSaves.ToMoney(chargeAmt),["NewChargeAmt"]=PaymentSaves.ToMoney(chargeAmtNew),
				["SuperFamilyHead"]=PaymentSaves.ToKey(patNumSuperFamilyHead),["DateStartFrom"]=dateStartFrom.Year<1880 ? null : PaymentSaves.ToDate(dateStartFrom),
				["Which"]=isEnabled==null ? "Both" : isEnabled.Value ? "Enabled" : "Disabled" };
		}

		///<summary>Recurring Charges History's Delete Pending. False when the charge is no longer pending.</summary>
		public static bool DeletePendingRecurring(long recurringChargeNum) {
			try {
				LedgerCalls.Save<ApiEmpty>(new object(),ApiOperations.DeletePendingRecurringCharge,null,null,LedgerCalls.Path("RecurringChargeNum",recurringChargeNum),what:"recurring charge");
				return true;
			}
			catch(ApiException ex) when(ex.Code==CodeNotPending || ex.Status==404) {
				return false;
			}
		}
	}
}
