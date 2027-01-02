// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.1 and 4.3 to 4.6): payments through the OpenPMS API: Edit Payment's Save with all its splits, its Delete, a refund with the adjustments that go with
// it, and the Income Transfer Manager. There is no payment before it is saved. The API checks, writes the payment, its splits, the recurring charge, the accounting transaction, what a plan's
// overpayment becomes, the collection agency's record and the security log, and works out the families' aging. Card charges are CardTransactionCalls'.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using Adjustment=OpenPmsDentalBusiness.Adjustment;
	using Payment=OpenPmsDentalBusiness.Payment;
	using PaySplit=OpenPmsDentalBusiness.PaySplit;

	///<summary>What Edit Payment's window saves.</summary>
	public sealed class PaymentToSave {
		public Payment PaymentCur { get; }
		///<summary>The payment and its splits as the window read them; null for a new one.</summary>
		public Payment? PaymentOld { get; }
		public List<PaySplit> ListPaySplitsOld { get; }
		///<summary>All it is to have.</summary>
		public List<PaySplit> ListPaySplits { get; }
		///<summary>The splits staff edited with Edit Anyway.</summary>
		public Func<PaySplit,bool> FuncIsEditAnyway { get; set; }=x => false;
		///<summary>As Payments.AlterLinkedEntries takes it: -1 for no change, 0 for none, else the account the money is deposited to.</summary>
		public long AccountNumDeposit { get; set; }=-1;
		///<summary>The saved card whose recurring charge this payment pays, when the window's user has just said so; else 0.</summary>
		public long CreditCardNum { get; set; }
		public bool IsFromCollections { get; set; }
		///<summary>What becomes of a plan's overpayment: true for principal, false for a prepayment, null when nothing is overpaid.</summary>
		public bool? IsOverpaymentOnPrincipal { get; set; }
		///<summary>PLAN-RECKON: the same for each plan that the payment puts too much on: true for principal. Only with PayPlanReckoning.</summary>
		public Dictionary<long,bool> DictPlanOverpayments { get; set; }=new Dictionary<long,bool>();
		///<summary>Mark as Processed, for a payment from online that the office has not dealt with; null for any other.</summary>
		public bool? IsProcessed { get; set; }
		///<summary>The card transaction the payment follows, 0 for none.</summary>
		public long CardTransactionNum { get; set; }
		///<summary>The questions the window has asked and that were answered with Yes.</summary>
		public List<string> ListAnswered { get; }=new List<string>();
		///<summary>The version that the window shows, when the API brought it; "" when not known.</summary>
		public string ETagShown { get; set; }="";

		public PaymentToSave(Payment payment,Payment? paymentOld,List<PaySplit> listPaySplits,List<PaySplit> listPaySplitsOld) {
			PaymentCur=payment;
			PaymentOld=paymentOld;
			ListPaySplits=listPaySplits;
			ListPaySplitsOld=listPaySplitsOld;
		}
	}

	///<summary>What the API stored.</summary>
	public sealed class PaymentStored {
		public Payment PaymentCur { get; }
		public List<PaySplit> ListPaySplits { get; }
		///<summary>The accounting transaction could not be made or changed: staff do it by hand. Only for a payment that a card transaction has made.</summary>
		public bool IsAccountingSkipped { get; }

		public PaymentStored(Payment payment,List<PaySplit> listPaySplits,bool isAccountingSkipped) {
			PaymentCur=payment;
			ListPaySplits=listPaySplits;
			IsAccountingSkipped=isAccountingSkipped;
		}
	}

	public static class PaymentSaves {
		///<summary>What a refusal calls what someone else changed.</summary>
		public const string What="payment";
		//The questions the program's windows ask before they save.
		public const string CodeNegativeUnearned="negative_unearned";
		public const string CodeTransferFromUnpaidProcedure="transfer_from_unpaid_procedure";
		public const string CodePlanOverpaid="plan_overpaid";
		public const string CodeCardTransaction="card_transaction";

		#region Edit Payment
		public static PaymentStored Save(PaymentToSave paymentToSave,Func<ApiQuestion,string?>? funcAsk) {
			ApiOperation apiOperation=ApiOperations.SavePayment;
			Payment? paymentOld=paymentToSave.PaymentOld;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(paymentToSave.PaymentCur,apiOperation,ToBody(paymentToSave),funcAsk,null,
				paymentOld==null ? (Func<string>?)null : () => CheckUnchanged(apiOperation,paymentOld,paymentToSave.ListPaySplitsOld),isCreating:paymentOld==null,what:What,
				eTagShown:paymentOld==null ? "" : paymentToSave.ETagShown,
				entry:paymentOld==null ? EnteredAgain.ForPayment(paymentToSave.PaymentCur,isCardRun:paymentToSave.CardTransactionNum!=0) : null,
				funcIsThere:paymentOld==null ? x => IsThere(apiOperation,LedgerCalls.ToRow<Payment>(x["Payment"],apiOperation)) : (Func<JsonObject,bool>?)null).Value!;
			PaymentStored paymentStored=ToStored(jsonObject,apiOperation);
			LedgerCalls.TakeStored(paymentToSave.PaymentCur,paymentStored.PaymentCur);
			return paymentStored;
		}

		private static bool IsThere(ApiOperation apiOperation,Payment payment) {
			return LedgerCalls.IsThere(apiOperation,payment,() => Read(payment.PayNum).paymentStored.PaymentCur,x => new object?[] { x.PatNum,ToMoney(x.PayAmt).ToJsonString(),x.PayDate.Date,x.PayType,x.CheckNum??"" },
				EnteredSinceQuestion.Describe);
		}

		///<summary>The note without a card number that somebody typed into it (owner, 2026-12-12: no card number reaches the API). A processor's number stays when the window read it behind its label or
		///in its line, or a card run has written it since; the payment's rows are not read for it, so another number that looks like a card's is masked.</summary>
		private static string GetNoteToSend(Payment payment,Payment? paymentOld) {
			return VendorDirect.CardNote.WithoutCardNumbers(payment.PayNote,payment.ProcessorNote+"\n"+paymentOld?.PayNote,payment.ExternalId);
		}

		private static JsonObject ToBody(PaymentToSave paymentToSave) {
			Payment payment=paymentToSave.PaymentCur;
			JsonObject body=new JsonObject();
			if(paymentToSave.PaymentOld!=null) {
				body["PayNum"]=paymentToSave.PaymentOld.PayNum;
			}
			body["PatNum"]=payment.PatNum;
			body["PayDate"]=ToDate(payment.PayDate);
			body["PayType"]=ToKey(payment.PayType);
			body["ClinicNum"]=LedgerCalls.ToClinic(payment.ClinicNum);
			body["PayAmt"]=ToMoney(payment.PayAmt);
			body["CheckNum"]=payment.CheckNum??"";
			body["BankBranch"]=payment.BankBranch??"";
			body["PayNote"]=GetNoteToSend(payment,paymentToSave.PaymentOld);
			if(payment.PaymentSource==CreditCardSource.None && (paymentToSave.PaymentOld==null || !CompareDouble.IsEqual(payment.MerchantFee,paymentToSave.PaymentOld.MerchantFee))) {
				body["MerchantFee"]=ToMoney(payment.MerchantFee);
			}
			body["Splits"]=ToSplits(paymentToSave.ListPaySplits,paymentToSave.FuncIsEditAnyway);
			if(paymentToSave.AccountNumDeposit!=-1) {//left out: no change
				body["DepositAccountNum"]=ToKey(paymentToSave.AccountNumDeposit);
			}
			AddRecurring(body,paymentToSave);
			if(paymentToSave.IsFromCollections) {
				body["IsFromCollections"]=true;
			}
			if(paymentToSave.IsOverpaymentOnPrincipal!=null) {
				body["PlanOverpayment"]=paymentToSave.IsOverpaymentOnPrincipal.Value ? "Principal" : "Prepayment";
			}
			AddPlanOverpayments(body,paymentToSave);
			if(paymentToSave.IsProcessed!=null) {
				body["IsProcessed"]=paymentToSave.IsProcessed.Value;
			}
			if(paymentToSave.CardTransactionNum!=0) {
				body["CardTransactionNum"]=paymentToSave.CardTransactionNum;
			}
			foreach(string code in paymentToSave.ListAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
			return body;
		}

		private static void AddPlanOverpayments(JsonObject jsonObject,PaymentToSave paymentToSave) {
			if(paymentToSave.DictPlanOverpayments.Count>0) {
				jsonObject["PlanOverpayments"]=new JsonArray(paymentToSave.DictPlanOverpayments.OrderBy(x => x.Key)
					.Select(x => (JsonNode?)new JsonObject { ["PayPlanNum"]=x.Key,["Becomes"]=x.Value ? "Principal" : "Prepayment" }).ToArray());
			}
		}

		///<summary>PLAN-RECKON: how each plan that a split is on would stand with the payment as it is on the screen (PayPlanReckoning). Nothing is written, and nothing is asked. Throws ApiException.</summary>
		public static List<PayPlanStandingShown> PreviewPlans(PaymentToSave paymentToSave) {
			ApiOperation apiOperation=ApiOperations.SavePayment;
			JsonObject body=ToBody(paymentToSave);
			body["PreviewOnly"]=true;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(new object(),apiOperation,body,isCreating:true,what:What).Value!;//without an ETag, also of a stored payment: nothing is written
			try {
				return (jsonObject["PayPlans"].Deserialize<List<PayPlanStanding>>(ApiJson.Options)??new List<PayPlanStanding>()).ConvertAll(PayPlanStandingShown.Of);
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"PayPlans");//the reason could quote a value
			}
		}

		///<summary>"Apply to Recurring Charge": the mark, its date and the card, when they are not stored so already.</summary>
		private static void AddRecurring(JsonObject body,PaymentToSave paymentToSave) {
			Payment payment=paymentToSave.PaymentCur;
			bool isRecurringChanged=payment.IsRecurringCC!=(paymentToSave.PaymentOld?.IsRecurringCC??false);
			bool hasRecurringCard=payment.IsRecurringCC && paymentToSave.CreditCardNum!=0;//also on a stored payment, or for another card: the API joins the payment to it
			if(isRecurringChanged || hasRecurringCard) {
				body["IsRecurringCharge"]=payment.IsRecurringCC;
			}
			if(hasRecurringCard) {
				body["CreditCardNum"]=paymentToSave.CreditCardNum;
			}
			//Also when the box was unchecked and checked again for another month in the same window.
			if(payment.IsRecurringCC && payment.RecurringChargeDate.Year>1880 && (isRecurringChanged || payment.RecurringChargeDate.Date!=paymentToSave.PaymentOld?.RecurringChargeDate.Date)) {
				body["RecurringChargeDate"]=ToDate(payment.RecurringChargeDate);
			}
		}

		///<summary>The payment a card transaction makes or completes when the card company approves it. PayDate, type, splits and account are checked by the API now, before money moves. With the mark of a
		///recurring charge: the approval writes the payment, and the recurring charges' run must not charge the card again, also when the window is never saved.</summary>
		internal static JsonObject ToDraft(PaymentToSave paymentToSave) {
			Payment payment=paymentToSave.PaymentCur;
			JsonObject jsonObject=new JsonObject();
			if(paymentToSave.PaymentOld!=null) {
				jsonObject["PayNum"]=paymentToSave.PaymentOld.PayNum;
			}
			jsonObject["PatNum"]=payment.PatNum;
			jsonObject["PayDate"]=ToDate(payment.PayDate);
			if(payment.PayType!=0) {//left out: the card company's type of the setup
				jsonObject["PayType"]=payment.PayType;
			}
			jsonObject["ClinicNum"]=LedgerCalls.ToClinic(payment.ClinicNum);
			string payNote=paymentToSave.PaymentOld!=null ? "" : GetNoteToSend(payment,null);//a stored payment has its note
			if(payNote!="") {//stands where the server writes the payment by itself; the note of a result comes in its place, CareCredit's own goes under it
				jsonObject["PayNote"]=payNote;
			}
			jsonObject["Splits"]=ToSplits(paymentToSave.ListPaySplits,paymentToSave.FuncIsEditAnyway);
			if(paymentToSave.AccountNumDeposit!=-1) {
				jsonObject["DepositAccountNum"]=ToKey(paymentToSave.AccountNumDeposit);
			}
			AddRecurring(jsonObject,paymentToSave);
			if(paymentToSave.IsFromCollections) {
				jsonObject["IsFromCollections"]=true;
			}
			AddPlanOverpayments(jsonObject,paymentToSave);
			return jsonObject;
		}

		///<summary>The ETag of the payment with its splits. Throws when someone else changed the payment or a split since the window read them: the program would have written over it.</summary>
		private static string CheckUnchanged(ApiOperation apiOperation,Payment paymentOld,List<PaySplit> listPaySplitsOld) {
			(PaymentStored paymentStored,string eTag)=Read(paymentOld.PayNum);
			if(!IsUnchanged(paymentStored,paymentOld,listPaySplitsOld)) {
				throw SetupListCalls.MakeChangedElsewhere(apiOperation,What);
			}
			return eTag;
		}

		///<summary>Whether the payment and its splits are still stored as the window has read them.</summary>
		public static bool IsUnchanged(PaymentStored paymentStored,Payment paymentOld,List<PaySplit> listPaySplitsOld) {
			HashSet<string> hashSetSplits=new HashSet<string>(listPaySplitsOld.Select(ToText),StringComparer.Ordinal);
			return paymentStored.PaymentCur.PayNum==paymentOld.PayNum && LedgerCalls.GetChanged(paymentStored.PaymentCur,paymentOld).Count==0 && hashSetSplits.SetEquals(paymentStored.ListPaySplits.Select(ToText));
		}

		///<summary>A split as a save sends it, to compare two.</summary>
		private static string ToText(PaySplit paySplit) {
			return ToSplit(paySplit,false).ToJsonString();
		}

		///<summary>The payment and its splits as they are stored now, with the ETag that a save, a refund and a delete take.</summary>
		public static (PaymentStored paymentStored,string eTag) Read(long payNum) {
			ApiOperation apiOperation=ApiOperations.GetPaymentWhole;
			ApiResponse<JsonObject> apiResponse=LedgerCalls.Read<JsonObject>(apiOperation,LedgerCalls.Path("PayNum",payNum));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			return (ToStored(apiResponse.Value!,apiOperation),apiResponse.ETag);
		}

		internal static PaymentStored ToStored(JsonObject jsonObject,ApiOperation apiOperation) {
			return new PaymentStored(LedgerCalls.ToRow<Payment>(jsonObject["Payment"],apiOperation),LedgerCalls.ToRows<PaySplit>(jsonObject["Splits"],apiOperation),
				jsonObject["AccountingTransactionSkipped"] is JsonValue jsonValue && jsonValue.TryGetValue(out bool isSkipped) && isSkipped);
		}

		///<summary>Edit Payment's Delete, and an income transfer saved without a split. funcAsk: a card charge that was not voided is asked about; Yes keeps the charge and deletes the payment.
		///</summary>
		public static void Delete(Payment payment,Payment paymentOld,List<PaySplit> listPaySplitsOld,Func<ApiQuestion,string?>? funcAsk,string eTagShown="") {
			ApiOperation apiOperation=ApiOperations.DeletePayment;
			Dictionary<string,long> pathValues=LedgerCalls.Path("PayNum",paymentOld.PayNum);
			(string name,string value)? query=null;
			while(true) {
				try {
					LedgerCalls.Delete(payment,apiOperation,pathValues,() => CheckUnchanged(apiOperation,paymentOld,listPaySplitsOld),What,query,eTagShown:eTagShown);
					return;
				}
				catch(ApiException ex) when(ex.Question?.Code==CodeCardTransaction && query==null && funcAsk!=null) {
					if(funcAsk(ex.Question)==null) {
						throw new ApiConfirmDeclinedException(ex);
					}
					query=("ConfirmedCardKept","true");
				}
			}
		}
		#endregion Edit Payment

		#region Splits
		public static JsonArray ToSplits(List<PaySplit> listPaySplits,Func<PaySplit,bool>? funcIsEditAnyway=null) {
			return new JsonArray(listPaySplits.Select(x => (JsonNode?)ToSplit(x,funcIsEditAnyway?.Invoke(x)??false)).ToArray());
		}

		private static JsonObject ToSplit(PaySplit paySplit,bool isEditAnyway) {
			JsonObject jsonObject=new JsonObject();
			if(paySplit.SplitNum!=0) {
				jsonObject["SplitNum"]=paySplit.SplitNum;
			}
			jsonObject["PatNum"]=paySplit.PatNum;
			jsonObject["SplitAmt"]=ToMoney(paySplit.SplitAmt);
			jsonObject["ProvNum"]=ToKey(paySplit.ProvNum);
			jsonObject["ClinicNum"]=ToKey(LedgerCalls.ToClinic(paySplit.ClinicNum));
			jsonObject["ProcNum"]=ToKey(paySplit.ProcNum);
			jsonObject["AdjNum"]=ToKey(paySplit.AdjNum);
			jsonObject["PayPlanNum"]=ToKey(paySplit.PayPlanNum);
			if(paySplit.SplitNum!=0 || !PayPlanReckoning.IsServed()) {//the charge: else the server enters one, for programs that read it; a stored split keeps what it has
				jsonObject["PayPlanChargeNum"]=ToKey(paySplit.PayPlanChargeNum);
			}
			jsonObject["PayPlanDebitType"]=paySplit.PayPlanDebitType.ToString();//the kind is always the program's: staff read "Payment (Principal)" by it
			jsonObject["UnearnedType"]=ToKey(paySplit.UnearnedType);
			if(isEditAnyway) {
				jsonObject["IsEditAnyway"]=true;
			}
			return jsonObject;
		}

		internal static JsonNode? ToKey(long key) {
			return key==0 ? null : JsonValue.Create(key);
		}

		///<summary>To the cent, as the database keeps what a window saves.</summary>
		internal static JsonNode ToMoney(double amount) {
			return JsonValue.Create(Math.Round((decimal)amount,2,MidpointRounding.AwayFromZero));
		}

		internal static JsonNode ToDate(DateTime date) {
			return JsonValue.Create(DateOnly.FromDateTime(date).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
		}
		#endregion Splits

		#region Refund
		///<summary>The Account module's Add Refund: the refund payment with its splits, and the adjustments that take off work that was not performed, in one save. payNumRefunded: the payment that
		///is given back. Returns what is stored.</summary>
		public static PaymentStored Refund(long payNumRefunded,PaymentToSave paymentToSave,List<Adjustment> listAdjustments,Func<ApiQuestion,string?>? funcAsk) {
			Payment payment=paymentToSave.PaymentCur;
			JsonObject body=new JsonObject { ["PayAmt"]=ToMoney(Math.Abs(payment.PayAmt)),["PayDate"]=ToDate(payment.PayDate),["CheckNum"]=payment.CheckNum??"",["BankBranch"]=payment.BankBranch??"",
				["MerchantFee"]=ToMoney(payment.MerchantFee),["PayNote"]=GetNoteToSend(payment,null),
				["Splits"]=ToSplits(paymentToSave.ListPaySplits,paymentToSave.FuncIsEditAnyway) };
			if(payment.PayType!=0) {
				body["PayType"]=payment.PayType;
			}
			if(paymentToSave.AccountNumDeposit!=-1) {
				body["DepositAccountNum"]=ToKey(paymentToSave.AccountNumDeposit);
			}
			if(listAdjustments.Count>0) {
				body["Adjustments"]=new JsonArray(listAdjustments.Select(x => (JsonNode?)AdjustmentSaves.ToCreate(x)).ToArray());
			}
			foreach(string code in paymentToSave.ListAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
			ApiOperation apiOperation=ApiOperations.RefundPayment;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(payment,apiOperation,body,funcAsk,LedgerCalls.Path("PayNum",payNumRefunded),() => Read(payNumRefunded).eTag,isCreating:true,
				what:What,entry:EnteredAgain.ForRefund(payNumRefunded,payment),funcIsThere:x => IsThere(apiOperation,LedgerCalls.ToRow<Payment>(x,apiOperation))).Value!;
			Payment paymentRefund=LedgerCalls.ToRow<Payment>(jsonObject,apiOperation);
			LedgerCalls.TakeStored(payment,paymentRefund);
			return Read(paymentRefund.PayNum).paymentStored;
		}
		#endregion Refund

		#region Income Transfer Manager
		///<summary>Works out the transfer as the account is now, and makes it. Returns what could not be moved, in the program's words; nothing to move makes no payment. saved: the window. A plan that
		///doesn't add up and the like are a refusal, with nothing written.</summary>
		public static List<string> Transfer(object saved,long patNum,DateTime dateAsOf,bool isRigorous,long clinicNum) {
			JsonObject body=new JsonObject { ["PatNum"]=patNum,["DateAsOf"]=ToDate(dateAsOf),["ClinicNum"]=LedgerCalls.ToClinic(clinicNum),["Logic"]=isRigorous ? "Rigorous" : "Fifo" };
			return LedgerCalls.Save<IncomeTransferMade>(saved,ApiOperations.CreateIncomeTransfer,body,isCreating:true,what:"account").Value!.Warnings;
		}

		///<summary>PLAN-RECKON: what moving a plan's money to whose it is would write today (PayPlanReckoning). Nothing is written.</summary>
		public static IncomeTransferMade PreviewPlanMove(long patNum,long payPlanNum,long clinicNum) {
			JsonObject body=ToPlanMove(patNum,payPlanNum,clinicNum);
			body["PreviewOnly"]=true;
			return LedgerCalls.Save<IncomeTransferMade>(new object(),ApiOperations.CreateIncomeTransfer,body,what:"account").Value!;
		}

		///<summary>Makes it as it was previewed. 409 account_changed when the account has changed since. saved: the window.</summary>
		public static void MakePlanMove(object saved,long patNum,long payPlanNum,long clinicNum,string basis) {
			JsonObject body=ToPlanMove(patNum,payPlanNum,clinicNum);
			body["Basis"]=basis;
			LedgerCalls.Save<IncomeTransferMade>(saved,ApiOperations.CreateIncomeTransfer,body,isCreating:true,what:"account");
		}

		private static JsonObject ToPlanMove(long patNum,long payPlanNum,long clinicNum) {
			return new JsonObject { ["PatNum"]=patNum,["DateAsOf"]=ToDate(DateTime.Today),["ClinicNum"]=LedgerCalls.ToClinic(clinicNum),["Logic"]="PayPlan",["PayPlanNum"]=payPlanNum };
		}

		///<summary>Edit Claim closed on a received claim whose payment was entered: the money that the claim leaves over is moved between its procedures and the family's unearned money, as
		///PaymentEdit.MakeIncomeTransferForClaimProcs did, where the practice wants it. After saveClaimEdit. Without the right to make a payment today nothing is done and nothing said. What could not be
		///moved is only in the log: the program showed nothing either. saved: the window. clinicNum: the one that staff work in; the API goes by the practice's setting for a payment's clinic.</summary>
		public static void TransferForClaim(object saved,long patNum,long claimNum,long clinicNum) {
			try {
				IncomeTransferMade incomeTransferMade=LedgerCalls.Save<IncomeTransferMade>(saved,ApiOperations.CreateIncomeTransfer,
					new JsonObject { ["PatNum"]=patNum,["ClinicNum"]=LedgerCalls.ToClinic(clinicNum),["Logic"]="ClaimReceived",["ClaimNum"]=claimNum },isCreating:true,what:"account").Value!;
				if(incomeTransferMade.Errors?.Count>0) {
					ApiLog.Write("MA-ROUTE-LEDGER: the income transfer of claim "+claimNum+" left "+incomeTransferMade.Errors.Count+" thing(s) as they were.");
				}
			}
			catch(ApiException ex) when(ex.Status==403) {
				ApiLog.Write("MA-ROUTE-LEDGER: no income transfer for claim "+claimNum+": "+ex.ToLogLine());
			}
		}
		#endregion Income Transfer Manager
	}
}
