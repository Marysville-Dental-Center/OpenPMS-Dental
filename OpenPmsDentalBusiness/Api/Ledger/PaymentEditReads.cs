// READS-PAYMENTS, piece P6 (docs/port-notes/READS-PAYMENTS.md, section 4): a payment with all that its window shows, in one answer of the OpenPMS API: getPaymentEdit, or getNewPaymentEdit for one that nothing has
// stored yet. The facts are made into the rows that the program's window works with. The splits on the screen are not the API's: the window puts them on the charges itself (PaymentEdit.LinkToAccountCharges).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using PayPlan=OpenPmsDentalBusiness.PayPlan;//the API has classes of its own by these names

	///<summary>Two are equal when they ask the same.</summary>
	public sealed class PaymentEditQuestion:IApiScreenAsked,IEquatable<PaymentEditQuestion> {
		///<summary>0 for one that nothing has stored yet.</summary>
		public long PayNum { get; }
		///<summary>Whose account the window is opened from: not always who paid.</summary>
		public long PatNum { get; }
		///<summary>Null: the family's charges, or the super family's when a split of the payment is on somebody of it outside the family.</summary>
		public bool? IsSuperFamily { get; }
		///<summary>The account as an income transfer sees it.</summary>
		public bool IsTransfer { get; }
		///<summary>Of the patient, 0 for none. Not a part of what is asked.</summary>
		public long SuperFamily { get; }

		public PaymentEditQuestion(long payNum,long patNum,bool? isSuperFamily,bool isTransfer,long superFamily=0) {
			SuperFamily=superFamily;
			PayNum=payNum;
			PatNum=patNum;
			IsSuperFamily=isSuperFamily;
			IsTransfer=isTransfer;
		}

		internal ApiOperation Operation => PayNum>0 ? ApiOperations.GetPaymentEdit : ApiOperations.GetNewPaymentEdit;

		public ApiCall MakeCall() {
			List<KeyValuePair<string,string>> query=new List<KeyValuePair<string,string>> { KeyValuePair.Create("PatNum",ProcedureCalls.ToText(PatNum)) };
			if(IsSuperFamily!=null) {
				query.Add(KeyValuePair.Create("Scope",IsSuperFamily.Value ? "SuperFamily" : "Family"));
			}
			if(PayNum==0) {//a stored one is what it is stored as; PaymentEditData asks for the charges again when the box says something else
				query.Add(KeyValuePair.Create("IsTransfer",IsTransfer ? "true" : "false"));
			}
			return new ApiCall(Operation) { PathValues=PayNum>0 ? LedgerCalls.Path("PayNum",PayNum) : null,Query=query };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:PatNum>0 ? new[] { PatNum } : null).WithRequest(MakeCall().Query!.Select(x => x.Key),key:PayNum>0 ? PayNum : (long?)null);
		}

		public bool Equals(PaymentEditQuestion? other) {
			return other!=null && PayNum==other.PayNum && PatNum==other.PatNum && IsSuperFamily==other.IsSuperFamily && IsTransfer==other.IsTransfer;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as PaymentEditQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(PayNum,PatNum,IsSuperFamily,IsTransfer);
		}
	}

	///<summary>One answer, made into what the window works with off its thread. The lists are not changed by the window, which copies what it works on.</summary>
	public sealed class PaymentEditData {
		public PaymentEditQuestion Question { get; }
		public PaymentEditWindow Answer { get; }
		///<summary>The payment with its splits; null for a new one.</summary>
		public PaymentStored? Stored { get; }
		///<summary>The version that the payment's saves take; "" for a new one.</summary>
		public string WholeETag { get; }
		///<summary>As Question.IsTransfer, without the payment's own splits.</summary>
		public AccountChargeRows ChargeRows { get; }
		public bool IsSuperFamily => ChargeRows.Answer.Scope=="SuperFamily";
		///<summary>Name, guarantor, provider and clinic of everybody in the answer and its charges.</summary>
		public List<Patient> ListPatients { get; }
		///<summary>Everybody who was merged into another patient.</summary>
		public HashSet<long> HashSetMerged { get; }
		///<summary>The members of the super family, the head first, when its charges were asked for; else empty.</summary>
		public List<Patient> ListPatientsSuperFamily { get; }
		///<summary>Without tokens.</summary>
		public SavedCards SavedCards { get; }
		///<summary>As the window offers them for a payment without a split: open ones that no insurance pays, of which the patient is the guarantor; when there are none, those of the family.</summary>
		public List<PayPlan> ListPayPlansValid { get; }

		///<summary>Throws ApiException when something is missing or cannot be read. Off the window's thread: it can ask more than the one answer.</summary>
		public PaymentEditData(PaymentEditQuestion paymentEditQuestion,JsonObject jsonObject) {
			Question=paymentEditQuestion;
			ApiOperation apiOperation=paymentEditQuestion.Operation;
			try {
				Answer=jsonObject.Deserialize<PaymentEditWindow>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"a part");//the reason could quote a value
			}
			WholeETag=Answer.WholeETag??"";
			if(paymentEditQuestion.PayNum>0) {
				Stored=PaymentSaves.ToStored(jsonObject,apiOperation);
				if(Stored.PaymentCur.PayNum!=paymentEditQuestion.PayNum || WholeETag=="") {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,WholeETag=="" ? nameof(Answer.WholeETag) : nameof(Answer.Payment));
				}
			}
			bool isSuperFamily=paymentEditQuestion.IsSuperFamily??Answer.AccountCharges.Scope=="SuperFamily";
			ApiListQuestion apiListQuestion=AccountChargeRows.AskForPayment(paymentEditQuestion.PatNum,isSuperFamily,paymentEditQuestion.IsTransfer,paymentEditQuestion.PayNum);
			ChargeRows=Answer.AccountCharges.IsTransfer==paymentEditQuestion.IsTransfer
				? AccountChargeRows.Read(apiListQuestion,jsonObject[nameof(Answer.AccountCharges)] as JsonObject??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(Answer.AccountCharges)))
				: AccountChargeRows.Read(apiListQuestion);
			ListPatients=Answer.Patients.Concat(ChargeRows.Answer.Patients).GroupBy(x => x.PatNum).Select(x => LedgerCalls.ToPatient(x.First())).ToList();
			HashSetMerged=Answer.Patients.Where(x => x.IsMerged).Select(x => x.PatNum).ToHashSet();
			ListPatientsSuperFamily=new List<Patient>();
			if(isSuperFamily) {//the answer does not say who is of the super family and who only of a plan
				long superFamily=paymentEditQuestion.SuperFamily;
				ListPatientsSuperFamily=superFamily<=0 ? new List<Patient>() : ApiRows.List(new PatientFilter { SuperFamily=superFamily }).FindAll(x => x.PatStatus!=PatientStatus.Deleted)
					.OrderByDescending(x => x.PatNum==superFamily).ThenBy(x => x.Guarantor).ThenByDescending(x => x.PatNum==x.Guarantor).ThenBy(x => x.IsBirthdateTold ? x.Birthdate : DateTime.MinValue).ToList();
			}
			SavedCards=new SavedCards(new SavedCardList { Items=Answer.CreditCards });
			List<PayPlan> listPayPlans=Answer.PayPlans.Where(x => !x.IsClosed && (x.Type=="Patient" || x.Type=="Dynamic")).Select(x => new PayPlan { PayPlanNum=x.PayPlanNum??0,PatNum=x.PatNum,Guarantor=x.Guarantor??0,
				PlanCategory=x.PlanCategory??0,PayPlanDate=x.Date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,IsDynamic=x.Type=="Dynamic" }).ToList();
			ListPayPlansValid=listPayPlans.FindAll(x => x.Guarantor==paymentEditQuestion.PatNum);
			if(ListPayPlansValid.Count==0) {
				HashSet<long> hashSetGroup=Answer.Patients.Where(x => x.IsInFamily).Select(x => x.PatNum).Concat(ListPatientsSuperFamily.Select(x => x.PatNum)).ToHashSet();
				ListPayPlansValid=listPayPlans.FindAll(x => hashSetGroup.Contains(x.PatNum));
			}
		}

		///<summary>For a window that needs it at once. Waits for it. Throws ApiException.</summary>
		public static PaymentEditData Read(PaymentEditQuestion paymentEditQuestion) {
			return new PaymentEditData(paymentEditQuestion,LedgerCalls.ReadNow(paymentEditQuestion.MakeCall()));
		}

		///<summary>What the window works on, as PaymentEdit.GetLoadData. payment: the window's. listPaySplits: those it starts with, its own to change.</summary>
		public PaymentEdit.LoadData ToLoadData(Patient patient,Family family,Payment payment,List<PaySplit> listPaySplits) {
			PaymentEdit.LoadData loadData=new PaymentEdit.LoadData { IsServed=true,PatCur=patient,Fam=family,SuperFam=new Family(ListPatientsSuperFamily),PaymentCur=payment,ListSplits=listPaySplits,ListCreditCards=SavedCards.ListCreditCards,
				ListProcsForSplits=new List<Procedure>() };
			SetCharges(loadData,family);
			if(Answer.Accounting!=null) {
				loadData.Transaction=new Transaction { TransactionNum=Answer.Accounting.TransactionNum };
			}
			PaymentOnlineTransaction? paymentOnlineTransaction=Answer.OnlineTransaction;
			DateTime dateTimeEntry=PracticeClock.FromApi(paymentOnlineTransaction?.DateTimeEntry);
			switch(paymentOnlineTransaction?.Processor) {//what the window shows of it; before a void or a refund its whole row is read
				case "XWeb":
					loadData.XWebResponse=new XWebResponse { XWebResponseNum=paymentOnlineTransaction.Number,PaymentNum=payment.PayNum,Amount=(double)paymentOnlineTransaction.Amount,DateTEntry=dateTimeEntry,
						TransactionType=paymentOnlineTransaction.TransType };
					break;
				case "PayConnect":
					loadData.PayConnectResponseWeb=new PayConnectResponseWeb { PayConnectResponseWebNum=paymentOnlineTransaction.Number,PayNum=payment.PayNum,Amount=(double)paymentOnlineTransaction.Amount,
						DateTimeEntry=dateTimeEntry,RefNumber=paymentOnlineTransaction.ReferenceNumber??"",TransType=ReadPayConnectType(paymentOnlineTransaction.TransType) };
					break;
				case "CareCredit":
					loadData.CareCreditWebResponse=new CareCreditWebResponse { CareCreditWebResponseNum=paymentOnlineTransaction.Number,PayNum=payment.PayNum,Amount=(double)paymentOnlineTransaction.Amount };
					break;
			}
			return loadData;
		}

		///<summary>The charges and who they are of, and the plans; everything else of loadData stays.</summary>
		public void SetCharges(PaymentEdit.LoadData loadData,Family family) {
			loadData.ChargeRows=ChargeRows;
			loadData.ListValidPayPlans=ListPayPlansValid;
			HashSet<long> hashSetProcNums=loadData.ListProcsForSplits.Select(x => x.ProcNum).ToHashSet();
			loadData.ListProcsForSplits.AddRange(ChargeRows.ListRows.Select(x => x.Entry.Tag).OfType<Procedure>().Where(x => !hashSetProcNums.Contains(x.ProcNum)));
			loadData.ListPatNumsServed=family.GetPatNums().Union(ListPatientsSuperFamily.Select(x => x.PatNum)).ToList();
			loadData.ListAssociatedPatients=ListPatients.ToList();
			if(ListPatientsSuperFamily.Count>0) {
				loadData.SuperFam=new Family(ListPatientsSuperFamily);
			}
		}

		private PayConnectService.transType ReadPayConnectType(string text) {
			return Enum.TryParse(text,out PayConnectService.transType transType) && Enum.IsDefined(transType) ? transType : throw ApiRowValues.MakeInvalidAnswer(Question.Operation.OperationId,nameof(Answer.OnlineTransaction));
		}
	}
}
