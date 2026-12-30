// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2, 4.23 and 4.27): saved cards through the OpenPMS API: Edit Credit Card's Save and Delete, the order, a move to another patient, the default
// procedures; a card that the card company stores (a SaveCard transaction); and the rows of X-Charge's report. No token and no whole card number is ever sent but the token of
// a card that a card transaction saves.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class CreditCardSaves {
		public const string What="credit card";
		//The questions Edit Credit Card asks before it saves.
		public const string CodeStopBeforeStart="stop_before_start";
		public const string CodeProcedureOnOtherCard="procedure_on_other_card";

		#region Edit Credit Card
		///<summary>A new card, last in the patient's order. listAnswered: the questions the window has asked and that were answered with Yes. copyOf: the card that this one is once more, with its token, which the API copies; null for a card without a token.</summary>
		public static void Create(CreditCard creditCard,CreditCard? copyOf,IEnumerable<string> listAnswered,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=ToBody(creditCard);
			body["PatNum"]=creditCard.PatNum;
			body["ClinicNum"]=LedgerCalls.ToClinic(creditCard.ClinicNum);
			if(copyOf!=null) {
				body["CopyOfCreditCardNum"]=copyOf.CreditCardNum;
			}
			SetAnswers(body,listAnswered);
			SavedCard savedCard=LedgerCalls.Save<SavedCard>(creditCard,ApiOperations.CreateCreditCard,body,funcAsk,isCreating:true,what:What).Value!;
			creditCard.CreditCardNum=savedCard.CreditCardNum;
			creditCard.ItemOrder=savedCard.ItemOrder;
			creditCard.IsNew=false;
		}

		///<summary>What the window changed. creditCardOld: the card as the window read it. Nothing is sent when nothing changed. A token the program dropped is not sent: the API drops it by the same
		///rule. isAtProcessor: the API tells the card company the new expiration first (CanChangeAtProcessor). Where it can't, or the company says no, the card is as it was: IsOfProcessor.</summary>
		public static void Update(CreditCard creditCard,CreditCard creditCardOld,IEnumerable<string> listAnswered,Func<ApiQuestion,string?>? funcAsk,bool isAtProcessor=false) {
			JsonObject jsonObjectOld=ToBody(creditCardOld);
			JsonObject body=new JsonObject(ToBody(creditCard).Where(x => !IsSame(x.Value,jsonObjectOld[x.Key])).Select(x => new KeyValuePair<string,JsonNode?>(x.Key,x.Value?.DeepClone())));
			if(body.Count==0) {
				return;
			}
			ApiOperation apiOperation=ApiOperations.UpdateCreditCard;
			SetAnswers(body,listAnswered);
			LedgerCalls.Save<SavedCard>(creditCard,apiOperation,body,funcAsk,Path(creditCardOld),() => {
				ApiResponse<SavedCard> apiResponse=LedgerCalls.Read<SavedCard>(ApiOperations.GetCreditCard,Path(creditCardOld));
				JsonObject jsonObjectStored=ToBody(ToCreditCard(apiResponse.Value!));
				if(body.Any(x => x.Key!="Answers" && !IsSame(jsonObjectStored[x.Key],jsonObjectOld[x.Key]) && !IsSame(jsonObjectStored[x.Key],x.Value))) {
					throw SetupListCalls.MakeChangedElsewhere(apiOperation,What);
				}
				return apiResponse.ETag;
			},what:What,timeout:isAtProcessor ? _timeoutAtProcessor : (TimeSpan?)null,query:isAtProcessor ? ("AtProcessor","true") : ((string name,string value)?)null);
		}

		///<summary>A card that the card company has forgotten already. xWebResponseNum: X-Web's answer to that, whose row loses the token too; 0 for none.</summary>
		public static void Delete(CreditCard creditCard,long xWebResponseNum=0) {
			LedgerCalls.Delete(creditCard,ApiOperations.DeleteCreditCard,Path(creditCard),() => LedgerCalls.Read<SavedCard>(ApiOperations.GetCreditCard,Path(creditCard)).ETag,What,
				xWebResponseNum==0 ? ((string name,string value)?)null : ("XWebResponseNum",xWebResponseNum.ToString(CultureInfo.InvariantCulture)));
		}

		private const string FEATURE_AT_PROCESSOR="RemovedAtProcessor";
		private const string FEATURE_CHANGE_AT_PROCESSOR="ChangedAtProcessor";
		public const string CodeProcessorUnclear="processor_unclear";
		///<summary>The card company said no: its words are in the refusal.</summary>
		public const string CodeProcessorRefused="processor_refused";
		///<summary>The card has to be removed by the program: its processor isn't the server's here.</summary>
		public const string CodeByWorkstation="by_workstation";
		///<summary>The answer waits for the processor, at most half a minute.</summary>
		private static readonly TimeSpan _timeoutAtProcessor=TimeSpan.FromSeconds(60);
		///<summary>Tests only: decides the half of CanDeleteAtProcessor and CanChangeAtProcessor that is in the capabilities.</summary>
		public static Func<bool>? FuncIsAtProcessorOverride { get; set; }

		///<summary>A card or bank account that PaySimple holds.</summary>
		public static bool IsOfPaySimple(CreditCard creditCard) {
			return creditCard.IsPaySimpleACH() || creditCard.CCSource==CreditCardSource.PaySimple;
		}

		///<summary>Global Payments V1's or X-Web's own card. One of X-Charge has the program on this computer ask X-Charge.</summary>
		public static bool IsOfWebProcessor(CreditCard creditCard) {
			return creditCard.IsXWeb() || creditCard.CCSource==CreditCardSource.EdgeExpressRCM || creditCard.CCSource==CreditCardSource.EdgeExpressCNP
				|| creditCard.CCSource==CreditCardSource.EdgeExpressPaymentPortal || creditCard.CCSource==CreditCardSource.EdgeExpressPaymentPortalGuest;
		}

		///<summary>What the API says when it did not have the card company do it: the card is as it was.</summary>
		public static bool IsOfProcessor(ApiException apiException) {
			return apiException.Code==CodeByWorkstation || apiException.Code==CodeProcessorUnclear || apiException.Code==CodeProcessorRefused;
		}

		///<summary>An API that can have PaySimple remove the card, or X-Web or Global Payments V1. Whether it does is in its answer (CodeByWorkstation).</summary>
		public static bool CanDeleteAtProcessor(CreditCard creditCard) {
			return (IsOfPaySimple(creditCard) || IsOfWebProcessor(creditCard)) && IsServedAtProcessor(FEATURE_AT_PROCESSOR);
		}

		///<summary>As CanDeleteAtProcessor, for a new expiration. PaySimple and PayConnect are told none: the API drops the token with it.</summary>
		public static bool CanChangeAtProcessor(CreditCard creditCard) {
			return IsOfWebProcessor(creditCard) && IsServedAtProcessor(FEATURE_CHANGE_AT_PROCESSOR);
		}

		private static bool IsServedAtProcessor(string feature) {
			if(FuncIsAtProcessorOverride!=null) {
				return FuncIsAtProcessorOverride();
			}
			SystemCapabilities? systemCapabilities=LedgerCalls.IsOn() ? ApiConnection.GetCapabilities() : null;
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,"/creditcards",feature);
		}

		///<summary>The API has the processor remove the card, then deletes it. Throws ApiException, the card is still here then: CodeByWorkstation, CodeProcessorUnclear, or a refusal.</summary>
		public static void DeleteAtProcessor(CreditCard creditCard) {
			LedgerCalls.Delete(creditCard,ApiOperations.DeleteCreditCard,Path(creditCard),() => LedgerCalls.Read<SavedCard>(ApiOperations.GetCreditCard,Path(creditCard)).ETag,What,
				("AtProcessor","true"),timeout:_timeoutAtProcessor);
		}

		private static Dictionary<string,long> Path(CreditCard creditCard) {
			return LedgerCalls.Path("CreditCardNum",creditCard.CreditCardNum);
		}

		private static void SetAnswers(JsonObject body,IEnumerable<string> listAnswered) {
			foreach(string code in listAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
		}

		private static bool IsSame(JsonNode? jsonNode1,JsonNode? jsonNode2) {
			return (jsonNode1?.ToJsonString()??"")==(jsonNode2?.ToJsonString()??"");
		}

		///<summary>What staff may change of a card, in the API's names. A whole number, which an old version may have stored, is masked.</summary>
		public static JsonObject ToBody(CreditCard creditCard) {
			return new JsonObject {
				["CCNumberMasked"]=CardNumberMask.Mask(creditCard.CCNumberMasked??""),
				["CCExpiration"]=ToDateOrNull(creditCard.CCExpiration),
				["CardHolderName"]=creditCard.CardHolderName??"",
				["Address"]=creditCard.Address??"",
				["Zip"]=creditCard.Zip??"",
				["Note"]=CardNote.WithoutCardNumbers(creditCard.Note,null),
				["PaymentType"]=PaymentSaves.ToKey(creditCard.PaymentType),
				["ChargeAmt"]=PaymentSaves.ToMoney(creditCard.ChargeAmt),
				["DateStart"]=ToDateOrNull(creditCard.DateStart),
				["DateStop"]=ToDateOrNull(creditCard.DateStop),
				["PayPlanNum"]=PaymentSaves.ToKey(creditCard.PayPlanNum),
				["ChargeFrequency"]=ToFrequency(creditCard.ChargeFrequency),
				["Procedures"]=new JsonArray(ToCodes(creditCard.Procedures).Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
				["ExcludeProcSync"]=creditCard.ExcludeProcSync,
				["CanChargeWhenNoBal"]=creditCard.CanChargeWhenNoBal,
				["IsRecurringActive"]=creditCard.IsRecurringActive
			};
		}

		private static JsonNode? ToDateOrNull(DateTime date) {
			return date.Year<1880 ? null : PaymentSaves.ToDate(date);
		}

		private static string[] ToCodes(string? procedures) {
			return (procedures??"").Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!="").ToArray();
		}

		///<summary>creditcard.ChargeFrequency, "0|1,15" or "1|2|1", as the API has it; null for none.</summary>
		private static JsonNode? ToFrequency(string? chargeFrequency) {
			string[] arrayParts=(chargeFrequency??"").Split('|');
			if(arrayParts.Length==2 && arrayParts[0]=="0") {
				int[] arrayDays=ToCodes(arrayParts[1]).Select(x => int.TryParse(x,NumberStyles.None,CultureInfo.InvariantCulture,out int day) ? day : 0).Where(x => x!=0).ToArray();
				return arrayDays.Length==0 ? null : new JsonObject { ["DaysOfMonth"]=new JsonArray(arrayDays.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) };
			}
			if(arrayParts.Length==3 && arrayParts[0]=="1" && Enum.TryParse(arrayParts[1],out DayOfWeekFrequency dayOfWeekFrequency) && Enum.IsDefined(typeof(DayOfWeekFrequency),dayOfWeekFrequency)
				&& Enum.TryParse(arrayParts[2],out DayOfWeek dayOfWeek) && Enum.IsDefined(typeof(DayOfWeek),dayOfWeek))
			{
				return new JsonObject { ["WeekDay"]=new JsonObject { ["Frequency"]=dayOfWeekFrequency.ToString(),["Day"]=dayOfWeek.ToString() } };
			}
			return null;
		}

		private static string FromFrequency(SavedCardChargeFrequency? savedCardChargeFrequency) {
			if(savedCardChargeFrequency?.WeekDay!=null && Enum.TryParse(savedCardChargeFrequency.WeekDay.Frequency,out DayOfWeekFrequency dayOfWeekFrequency)
				&& Enum.TryParse(savedCardChargeFrequency.WeekDay.Day,out DayOfWeek dayOfWeek))
			{
				return "1|"+((int)dayOfWeekFrequency).ToString(CultureInfo.InvariantCulture)+"|"+((int)dayOfWeek).ToString(CultureInfo.InvariantCulture);
			}
			return savedCardChargeFrequency?.DaysOfMonth==null ? "" : "0|"+string.Join(", ",savedCardChargeFrequency.DaysOfMonth.Select(x => x.ToString(CultureInfo.InvariantCulture)));
		}

		///<summary>The columns of ToBody as the API has them stored.</summary>
		internal static CreditCard ToCreditCard(SavedCard savedCard) {
			return new CreditCard {
				CreditCardNum=savedCard.CreditCardNum,PatNum=savedCard.PatNum,CCNumberMasked=savedCard.CCNumberMasked??"",CCExpiration=ToDateTime(savedCard.CCExpiration),
				CardHolderName=savedCard.CardHolderName??"",Address=savedCard.Address??"",Zip=savedCard.Zip??"",Note=savedCard.Note??"",PaymentType=savedCard.PaymentType??0,
				ChargeAmt=(double)(savedCard.ChargeAmt??0),DateStart=ToDateTime(savedCard.DateStart),DateStop=ToDateTime(savedCard.DateStop),PayPlanNum=savedCard.PayPlanNum??0,
				ChargeFrequency=FromFrequency(savedCard.ChargeFrequency),Procedures=string.Join(",",savedCard.Procedures??new List<string>()),ExcludeProcSync=savedCard.ExcludeProcSync??false,
				CanChargeWhenNoBal=savedCard.CanChargeWhenNoBal??false,IsRecurringActive=savedCard.IsRecurringActive??false
			};
		}

		private static DateTime ToDateTime(DateOnly? dateOnly) {
			return dateOnly==null ? DateTime.MinValue : dateOnly.Value.ToDateTime(TimeOnly.MinValue);
		}
		#endregion Edit Credit Card

		#region Credit Card Manage
		///<summary>The card becomes the last one of the other patient.</summary>
		public static void Move(CreditCard creditCard,long patNum) {
			LedgerCalls.Save<SavedCard>(creditCard,ApiOperations.MoveCreditCard,new JsonObject { ["PatNum"]=patNum },null,Path(creditCard),
				() => LedgerCalls.Read<SavedCard>(ApiOperations.GetCreditCard,Path(creditCard)).ETag,what:What);
		}

		///<summary>saved: the window. listCreditCards: every card of the patient, the default one first.</summary>
		public static void SetOrder(object saved,long patNum,List<CreditCard> listCreditCards) {
			LedgerCalls.Save<SavedCardList>(saved,ApiOperations.SetCreditCardOrder,new JsonObject { ["PatNum"]=patNum,
				["CreditCardNums"]=new JsonArray(listCreditCards.Select(x => (JsonNode?)JsonValue.Create(x.CreditCardNum)).ToArray()) },what:What);
		}

		///<summary>The default procedures on every card that takes part.</summary>
		public static void SetDefaultProcedures(List<string> listProcCodes) {
			LedgerCalls.Save<JsonObject>(new object(),ApiOperations.SetDefaultCardProcedures,new JsonObject { ["ProcCodes"]=new JsonArray(listProcCodes.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) },
				what:What);
		}
		#endregion Credit Card Manage

		#region X-Charge's report
		private const int ROWS_MAX=5000;

		///<summary>The rows of one file: all or none of each part. A row that is there already is replaced, or left when nothing of it differs.</summary>
		public static void ImportXChargeTransactions(List<XChargeTransaction> listXChargeTransactions) {
			for(int i=0;i<listXChargeTransactions.Count;i+=ROWS_MAX) {
				LedgerCalls.Save<XChargeRowsImported>(new object(),ApiOperations.ImportXChargeTransactions,
					new JsonObject { ["Rows"]=new JsonArray(listXChargeTransactions.Skip(i).Take(ROWS_MAX).Select(x => (JsonNode?)ToRow(x)).ToArray()) },what:"X-Charge report");
			}
		}

		private static JsonObject ToRow(XChargeTransaction xChargeTransaction) {
			return new JsonObject { ["TransType"]=xChargeTransaction.TransType??"",["Amount"]=PaymentSaves.ToMoney(xChargeTransaction.Amount),["CCEntry"]=xChargeTransaction.CCEntry??"",
				["PatNum"]=xChargeTransaction.PatNum,["Result"]=xChargeTransaction.Result??"",["ClerkID"]=xChargeTransaction.ClerkID??"",["ResultCode"]=xChargeTransaction.ResultCode??"",
				["Expiration"]=xChargeTransaction.Expiration??"",["CCType"]=xChargeTransaction.CCType??"",["CreditCardNum"]=CardNumberMask.Mask(xChargeTransaction.CreditCardNum??""),
				["BatchNum"]=xChargeTransaction.BatchNum??"",["ItemNum"]=xChargeTransaction.ItemNum??"",["ApprCode"]=xChargeTransaction.ApprCode??"",
				["TransactionDateTime"]=PracticeClock.ToApiText(xChargeTransaction.TransactionDateTime),["BatchTotal"]=PaymentSaves.ToMoney(xChargeTransaction.BatchTotal) };
		}
		#endregion X-Charge's report
	}
}
