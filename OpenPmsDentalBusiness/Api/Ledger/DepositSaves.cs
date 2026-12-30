// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.25): deposit slips through the OpenPMS API: Edit Deposit Slip's Save with the payments on it, the draft that Print makes, the mark that QuickBooks
// has it, and Delete. The API checks the payments, writes the deposit, its number on them, its accounting transaction and the security log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
	using Deposit=OpenPmsDentalBusiness.Deposit;
	using Payment=OpenPmsDentalBusiness.Payment;

	///<summary>What Edit Deposit Slip's window saves.</summary>
	public sealed class DepositToSave {
		public Deposit DepositCur { get; }
		///<summary>The deposit as the window read it; null for a new one.</summary>
		public Deposit? DepositOld { get; }
		///<summary>What is on it, for a new deposit and its draft; null for a finished one, whose payments never change.</summary>
		public List<Payment>? ListPayments { get; set; }
		public List<ClaimPayment>? ListClaimPayments { get; set; }
		///<summary>The account it is deposited into, 0 when it makes no accounting transaction.</summary>
		public long AccountNum { get; set; }
		///<summary>Printed, or made into a PDF, before it is saved.</summary>
		public bool IsDraft { get; set; }
		///<summary>"Desktop" or "Online" when QuickBooks has just taken it, else "".</summary>
		public string SentToQuickBooks { get; set; }="";
		public List<string> ListAnswered { get; }=new List<string>();
		///<summary>What the window filled the bank account of a new deposit with (NewDepositData.BankAccountInfo): the practice's own number, which nobody typed. "" for a stored one.</summary>
		public string BankAccountInfoGiven { get; set; }="";

		public DepositToSave(Deposit deposit,Deposit? depositOld) {
			DepositCur=deposit;
			DepositOld=depositOld;
		}
	}

	public static class DepositSaves {
		///<summary>What a refusal calls what someone else changed.</summary>
		public const string What="deposit";
		///<summary>A payment is on another deposit by now.</summary>
		public const string CodeAlreadyDeposited="already_deposited";
		public const string CodeSlipFull="slip_full";
		public const string CodeQuickBooksSlipFull="quickbooks_slip_full";
		public const string QuickBooksDesktop="Desktop";
		public const string QuickBooksOnline="Online";

		///<summary>Saves the deposit, and gives it its number and what is stored.</summary>
		public static void Save(DepositToSave depositToSave,Func<ApiQuestion,string?>? funcAsk) {
			ApiOperation apiOperation=ApiOperations.SaveDeposit;
			Deposit? depositOld=depositToSave.DepositOld;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(depositToSave.DepositCur,apiOperation,ToBody(depositToSave),funcAsk,null,
				depositOld==null ? (Func<string>?)null : () => CheckUnchanged(apiOperation,depositToSave.DepositCur,depositOld),isCreating:depositOld==null,what:What,
				funcIsThere:depositOld==null ? x => IsThere(apiOperation,x) : (Func<JsonObject,bool>?)null).Value!;
			LedgerCalls.TakeStored(depositToSave.DepositCur,LedgerCalls.ToRow<Deposit>(jsonObject["Deposit"],apiOperation));
		}

		///<summary>The draft that Print makes, when it got no answer: it is sent once more, as it was, before the deposit is saved, for one with other content would be refused while the draft is there. Returns the
		///draft as it is stored; null when there is none to settle, or when it is not there (refused, or deleted since): the save that comes next says why, in the window's words. Throws ApiException when it got no
		///answer again.</summary>
		public static Deposit? SettleDraft(Deposit deposit) {
			ApiKeptSave? apiKeptSave=LedgerCalls.GetSession().KeptSaves.Get(deposit);
			ApiOperation apiOperation=ApiOperations.SaveDeposit;
			if(apiKeptSave==null || !(apiKeptSave.Body["IsDraft"] is JsonValue jsonValue) || !jsonValue.TryGetValue(out bool isDraft) || !isDraft || apiKeptSave.Body["DepositNum"]!=null) {
				return null;
			}
			try {
				return LedgerCalls.ToRow<Deposit>(LedgerCalls.Save<JsonObject>(deposit,apiOperation,apiKeptSave.Body.DeepClone(),isCreating:true,what:What,funcIsThere:x => IsThere(apiOperation,x)).Value!["Deposit"],apiOperation);
			}
			catch(ApiException ex) when(MoneySaves.IsRefused(ex) && !LedgerCalls.IsPartThere(ex) && ex.Code!=MoneySaves.CodeChangedSince) {
				ApiLog.Write("MA-ROUTE-LEDGER: the draft of a deposit that got no answer is not there: "+ex.ToLogLine());
				return null;
			}
		}

		private static bool IsThere(ApiOperation apiOperation,JsonObject jsonObject) {
			Deposit deposit=LedgerCalls.ToRow<Deposit>(jsonObject["Deposit"],apiOperation);
			ApiOperation apiOperationRead=ApiOperations.GetDepositWhole;
			return LedgerCalls.IsThere(apiOperation,deposit,
				() => LedgerCalls.ToRow<Deposit>(LedgerCalls.Read<JsonObject>(apiOperationRead,LedgerCalls.Path("DepositNum",deposit.DepositNum)).Value!["Deposit"],apiOperationRead),
				x => new object?[] { x.DateDeposit.Date,PaymentSaves.ToMoney(x.Amount).ToJsonString(),x.Batch??"" },x => x.Amount.ToStringNetFx("c")+", "+x.DateDeposit.ToShortDateString());
		}

		private static JsonObject ToBody(DepositToSave depositToSave) {
			Deposit deposit=depositToSave.DepositCur;
			JsonObject body=new JsonObject();
			if(depositToSave.DepositOld!=null) {
				body["DepositNum"]=depositToSave.DepositOld.DepositNum;
			}
			body["DateDeposit"]=PaymentSaves.ToDate(deposit.DateDeposit);
			Deposit? depositOld=depositToSave.DepositOld;
			body["BankAccountInfo"]=ToSend(deposit.BankAccountInfo,depositOld?.BankAccountInfo,
				() => TypedNotes.GetBankNumbersKnown().Append(depositToSave.BankAccountInfoGiven).Append(depositOld?.BankAccountInfo).ToArray());
			body["Memo"]=ToSend(deposit.Memo,depositOld?.Memo,null);
			body["Batch"]=ToSend(deposit.Batch,depositOld?.Batch,null);
			body["DepositAccountNum"]=deposit.DepositAccountNum;
			if(depositToSave.ListPayments!=null) {
				body["Payments"]=new JsonArray(depositToSave.ListPayments.Select(x => (JsonNode?)new JsonObject { ["PayNum"]=x.PayNum,["PayAmt"]=PaymentSaves.ToMoney(x.PayAmt) }).ToArray());
			}
			if(depositToSave.ListClaimPayments!=null) {
				body["ClaimPayments"]=new JsonArray(depositToSave.ListClaimPayments.Select(x => (JsonNode?)new JsonObject { ["ClaimPaymentNum"]=x.ClaimPaymentNum,
					["CheckAmt"]=PaymentSaves.ToMoney(x.CheckAmt) }).ToArray());
			}
			if(depositToSave.AccountNum!=0) {
				body["AccountNum"]=depositToSave.AccountNum;
			}
			if(depositToSave.IsDraft) {
				body["IsDraft"]=true;
			}
			if(depositToSave.SentToQuickBooks!="") {
				body["SentToQuickBooks"]=depositToSave.SentToQuickBooks;
			}
			foreach(string code in depositToSave.ListAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
			return body;
		}

		///<summary>A text that nobody changed goes as it is stored, line ends aside, whatever else of the slip was changed. Any other is masked like a note. funcGetNumbers, for the bank account: the numbers
		///that stay whole in it, also when they look like a card's. That are the practice's and the clinics' that this computer has, the one that the window filled the field with, and the stored one, also
		///when the setup has another by now: a finished slip keeps the account that it was made for.</summary>
		private static string ToSend(string? text,string? textStored,Func<string?[]>? funcGetNumbers) {
			if(textStored!=null && TypedNotes.IsSameText(text??"",textStored)) {
				return textStored;
			}
			string masked=VendorDirect.CardNote.WithoutCardNumbers(text,null);
			return masked==(text??"") || funcGetNumbers==null ? masked : VendorDirect.CardNote.WithoutCardNumbers(text,null,funcGetNumbers());
		}

		///<summary>The ETag of the deposit with what is on it. Throws when someone else changed one of its own columns since the window read them.</summary>
		private static string CheckUnchanged(ApiOperation apiOperation,Deposit deposit,Deposit depositOld) {
			ApiOperation apiOperationRead=ApiOperations.GetDepositWhole;
			ApiResponse<JsonObject> apiResponse=LedgerCalls.Read<JsonObject>(apiOperationRead,LedgerCalls.Path("DepositNum",depositOld.DepositNum));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperationRead.OperationId,"its ETag");
			}
			Deposit depositStored=LedgerCalls.ToRow<Deposit>(apiResponse.Value!["Deposit"],apiOperationRead);
			HashSet<string> hashSetElsewhere=new HashSet<string>(LedgerCalls.GetChanged(depositStored,depositOld).Select(x => x.Column.Name),StringComparer.Ordinal);
			hashSetElsewhere.IntersectWith(LedgerCalls.GetChanged(depositStored,deposit).Select(x => x.Column.Name));//stored as this save would have it: no conflict
			if(hashSetElsewhere.Count>0) {
				throw SetupListCalls.MakeChangedElsewhere(apiOperation,What);
			}
			return apiResponse.ETag;
		}

		///<summary>The ETag of the deposit as the window read it, for a request about it. Throws when someone else changed it since.</summary>
		internal static string GetETag(ApiOperation apiOperation,Deposit depositOld) {
			return CheckUnchanged(apiOperation,depositOld,depositOld);
		}

		///<summary>Deletes the deposit; its payments can be deposited again. A draft too, when the window closes without saving. funcAskInDoubt: whether to delete one of which it isn't known whether
		///QuickBooks Online has it; a No throws ApiConfirmDeclinedException, with nothing deleted. Null: the refusal stands.</summary>
		public static void Delete(Deposit deposit,Deposit depositOld,Func<bool>? funcAskInDoubt=null) {
			void Send((string name,string value)? query) {
				LedgerCalls.Delete(deposit,ApiOperations.DeleteDeposit,LedgerCalls.Path("DepositNum",depositOld.DepositNum),() => GetETag(ApiOperations.DeleteDeposit,depositOld),What,query);
			}
			try {
				Send(null);
			}
			catch(ApiException ex) when(ex.Code==SetupListCalls.CodeConfirmRequired && ex.ConfirmReason==QuickBooksOnlineCalls.ReasonSendInDoubt && funcAskInDoubt!=null) {
				if(!funcAskInDoubt()) {
					throw new ApiConfirmDeclinedException(ex);
				}
				Send(("Confirm",QuickBooksOnlineCalls.ReasonSendInDoubt));
			}
		}

		///<summary>The automatic deposit of an insurance payment, made and changed with that payment in one call.</summary>
		public static ClaimPaymentAutoDeposit ToAutomatic(Deposit deposit) {
			return new ClaimPaymentAutoDeposit { DateDeposit=DateOnly.FromDateTime(deposit.DateDeposit),Batch=VendorDirect.CardNote.WithoutCardNumbers(deposit.Batch,null),DepositAccountNum=deposit.DepositAccountNum };
		}
	}
}
