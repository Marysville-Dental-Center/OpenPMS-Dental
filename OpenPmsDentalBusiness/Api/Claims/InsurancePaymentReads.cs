// READS-INSPAY (docs/port-notes/READS-INSPAY.md): the insurance payments, one of them with its claims, and the claims that have none, from listInsurancePayments, getClaimPaymentEdit and listOutstandingClaims.
// The answers have facts; here they are made into the rows that the windows read from the database, so that they fill themselves the same either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using DbClaimPaySplit=OpenPmsDentalBusiness.ClaimPaySplit;
using DbDeposit=OpenPmsDentalBusiness.Deposit;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>What the answers about insurance payments have in common.</summary>
	public abstract class InsurancePaymentAnswer:ClaimAnswer {
		private protected InsurancePaymentAnswer(ApiOperation apiOperation):base(apiOperation) {
		}

		///<summary>As the windows' lists show a claim (Claims.GetAttachedToPayment, Claims.GetOutstandingClaims).</summary>
		private protected DbClaimPaySplit MakeSplit(ClaimPaySplit claimPaySplit) {
			return new DbClaimPaySplit { ClaimNum=claimPaySplit.ClaimNum,PatNum=claimPaySplit.PatNum,PatName=claimPaySplit.PatName,Carrier=claimPaySplit.CarrierName,DateClaim=ToDateTime(claimPaySplit.DateService),
				ProvAbbr=Providers.GetAbbr(claimPaySplit.ProvTreat??0),ClinicDesc=Clinics.GetDesc(claimPaySplit.ClinicNum??0),ClaimStatus=claimPaySplit.ClaimStatus,
				ClaimIdentifier=claimPaySplit.ClaimIdentifier,FeeBilled=(double)claimPaySplit.FeeBilled,InsPayAmt=(double)claimPaySplit.InsPayAmt };
		}

		///<summary>From which day on everything is in the list; year 1 when all of it is. It has to go back from page to page.</summary>
		private protected DateTime ReadNextOlder(JsonObject jsonObject,DateTime dateBefore) {
			DateTime dateNext=ReadDate(jsonObject,"ItemsNext");
			if(dateNext.Year>1 && dateBefore.Year>1 && dateNext>=dateBefore) {
				throw MakeInvalid("ItemsNext");
			}
			return dateNext;
		}
	}

	public static class InsurancePaymentReads {
		///<summary>Whether this build reads the insurance payments through the API, answered without the API. They belong to the claims.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Claims);
		}

		///<summary>For a caller that waits for the answer. Null: the payment does not exist any more. Throws ApiException.</summary>
		public static InsurancePaymentData? Read(long claimPaymentNum,bool hasSecondaryClaims=false) {
			if(claimPaymentNum<=0) {
				return null;
			}
			InsurancePaymentQuestion insurancePaymentQuestion=new InsurancePaymentQuestion(claimPaymentNum,hasSecondaryClaims);
			try {
				return new InsurancePaymentData(insurancePaymentQuestion,SetupLists.SetupListCalls.Send<JsonObject>(insurancePaymentQuestion.MakeCall()).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>For whether a day is in the future: the server's time as the program has always asked for it, or, read through the API, the practice's time of this computer's clock without a call.</summary>
		public static DateTime GetNow() {
			return IsOn() ? PracticeClock.FromApi(DateTimeOffset.Now) : MiscData.GetNowDateTime();
		}

		internal static ApiScreenScope MakeScope(KeyValuePair<string,string>[] arrayParameters,long? key=null) {
			return new ApiScreenScope().WithRequest(arrayParameters.Select(x => x.Key),funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:key);
		}
	}

	#region One payment
	///<summary>The question for one insurance payment. Two are equal when they ask the same.</summary>
	public sealed class InsurancePaymentQuestion:IApiScreenAsked,IEquatable<InsurancePaymentQuestion> {
		public long ClaimPaymentNum { get; }
		///<summary>With the claims of a further insurance for the same work, for when the payment is finished.</summary>
		public bool HasSecondaryClaims { get; }

		public InsurancePaymentQuestion(long claimPaymentNum,bool hasSecondaryClaims=false) {
			ClaimPaymentNum=claimPaymentNum;
			HasSecondaryClaims=hasSecondaryClaims;
		}

		private KeyValuePair<string,string>[] ToParameters() {
			return HasSecondaryClaims ? new[] { KeyValuePair.Create("Parts","SecondaryClaims") } : new KeyValuePair<string,string>[0];
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetClaimPaymentEdit) { PathValues=new Dictionary<string,long> { [nameof(ClaimPaymentNum)]=ClaimPaymentNum },Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		///<summary>Whose claims they are the answer says (Covers).</summary>
		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(ToParameters(),ClaimPaymentNum);
		}

		public bool Equals(InsurancePaymentQuestion? other) {
			return other!=null && ClaimPaymentNum==other.ClaimPaymentNum && HasSecondaryClaims==other.HasSecondaryClaims;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as InsurancePaymentQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(ClaimPaymentNum,HasSecondaryClaims);
		}
	}

	///<summary>An answer, made off the window's thread.</summary>
	public sealed class InsurancePaymentData:InsurancePaymentAnswer {
		///<summary>A copy of it is the window's to change.</summary>
		public DbClaimPayment ClaimPayment { get; }
		public bool HasEob { get; }
		///<summary>Null: on none. It has what the payment's window shows of it: its day, account, amount and batch.</summary>
		public DbDeposit? Deposit { get; }
		///<summary>The deposit was made for this payment alone (ClaimPayments.HasAutoDeposit).</summary>
		public bool HasAutoDeposit { get; }
		///<summary>All its claims, whatever their clinic, numbered from 1 without a gap.</summary>
		public IReadOnlyList<DbClaimPaySplit> ListClaims { get; }
		public double TotalAttached { get; }
		///<summary>One for each patient and day. Null when they were not asked for.</summary>
		public IReadOnlyList<(DateTime dateProc,long patNum,string patName)>? ListSecondaryClaims { get; }

		///<summary>Throws ApiException when something is missing or cannot be read: missing is not empty.</summary>
		public InsurancePaymentData(InsurancePaymentQuestion insurancePaymentQuestion,JsonObject jsonObject):base(ApiOperations.GetClaimPaymentEdit) {
			ClaimPaymentEditData claimPaymentEditData=ReadFacts<ClaimPaymentEditData>(jsonObject,"the answer");
			ClaimPayment=ReadRow<DbClaimPayment>((Need(jsonObject,"ClaimPayment") as JsonObject)??throw MakeInvalid("ClaimPayment"));
			if(ClaimPayment.ClaimPaymentNum!=insurancePaymentQuestion.ClaimPaymentNum) {
				throw MakeInvalid("ClaimPayment");
			}
			HasEob=claimPaymentEditData.HasEob;
			ClaimPaymentEditDataDeposit? deposit=claimPaymentEditData.Deposit;
			if(deposit!=null) {
				HasAutoDeposit=deposit.IsAuto;
				Deposit=new DbDeposit { DepositNum=deposit.DepositNum,DateDeposit=ToDateTime(deposit.DateDeposit),DepositAccountNum=deposit.DepositAccountNum??0,Amount=(double)deposit.Amount,Batch=deposit.Batch };
			}
			ListClaims=claimPaymentEditData.Claims.Select(MakeAttached).ToList();
			TotalAttached=(double)claimPaymentEditData.TotalAttached;
			if(insurancePaymentQuestion.HasSecondaryClaims) {
				ListSecondaryClaims=(claimPaymentEditData.SecondaryClaims??throw MakeInvalid("SecondaryClaims")).Select(x => (ToDateTime(x.ProcDate),x.PatNum,x.PatName)).ToList();
			}
		}

		private DbClaimPaySplit MakeAttached(ClaimPaymentEditDataClaimsItem claim) {
			DbClaimPaySplit claimPaySplit=MakeSplit(new ClaimPaySplit { ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,PatName=claim.PatName,CarrierName=claim.CarrierName,DateService=claim.DateService,
				ProvTreat=claim.ProvTreat,ClinicNum=claim.ClinicNum,ClaimStatus=claim.ClaimStatus,ClaimIdentifier=claim.ClaimIdentifier,FeeBilled=claim.FeeBilled,InsPayAmt=claim.InsPayAmt });
			claimPaySplit.PaymentRow=claim.PaymentRow;
			claimPaySplit.ClaimPaymentNum=ClaimPayment.ClaimPaymentNum;
			return claimPaySplit;
		}

		///<summary>For who gives the row to code that changes it.</summary>
		public DbClaimPayment CopyPayment() {
			return ClaimPayment.Copy();
		}
	}
	#endregion One payment

	#region The payments of some days
	///<summary>The question for the insurance payments of some days. Two are equal when they ask the same.</summary>
	public sealed class InsurancePaymentListQuestion:IApiScreenAsked,IEquatable<InsurancePaymentListQuestion> {
		///<summary>Year 1: from the first.</summary>
		public DateTime DateFrom { get; }
		///<summary>Year 1, as the empty box is read: none are that old.</summary>
		public DateTime DateTo { get; }
		///<summary>0: of all clinics that the user may see, and of none.</summary>
		public long ClinicNum { get; }
		///<summary>0: of all groups.</summary>
		public long PayGroup { get; }
		///<summary>For the older ones alone: those before this day. Year 1 for the first question.</summary>
		public DateTime DateBefore { get; private set; }

		public InsurancePaymentListQuestion(DateTime dateFrom,DateTime dateTo,long clinicNum=0,long payGroup=0) {
			DateFrom=dateFrom.Date;
			DateTo=dateTo.Date;
			ClinicNum=clinicNum;
			PayGroup=payGroup;
		}

		public InsurancePaymentListQuestion MakeForOlder(DateTime dateBefore) {
			return new InsurancePaymentListQuestion(DateFrom,DateTo,ClinicNum,PayGroup) { DateBefore=dateBefore };
		}

		private KeyValuePair<string,string>[] ToParameters() {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>> {
				KeyValuePair.Create("DateFrom",AppointmentCalls.ToDate(DateFrom)),
				KeyValuePair.Create("DateTo",AppointmentCalls.ToDate(DateTo)),
			};
			if(ClinicNum>0) {
				listParameters.Add(KeyValuePair.Create("ClinicNum",POut.Long(ClinicNum)));
			}
			if(PayGroup>0) {
				listParameters.Add(KeyValuePair.Create("PayGroup",POut.Long(PayGroup)));
			}
			if(DateBefore.Year>1) {
				listParameters.Add(KeyValuePair.Create("ItemsBefore",AppointmentCalls.ToDate(DateBefore)));
			}
			return listParameters.ToArray();
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.ListInsurancePayments) { Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(ToParameters());
		}

		public bool Equals(InsurancePaymentListQuestion? other) {
			return other!=null && DateFrom==other.DateFrom && DateTo==other.DateTo && ClinicNum==other.ClinicNum && PayGroup==other.PayGroup && DateBefore==other.DateBefore;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as InsurancePaymentListQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(DateFrom,DateTo,ClinicNum,PayGroup,DateBefore);
		}
	}

	///<summary>An answer, made off the window's thread; afterwards only one thread uses it.</summary>
	public sealed class InsurancePaymentListData:InsurancePaymentAnswer,IApiPagedData<InsurancePaymentListQuestion> {
		private DateTime _dateNext;
		public InsurancePaymentListQuestion Question { get; }
		///<summary>The oldest first, as ClaimPayments.GetForDateRange has them.</summary>
		public IReadOnlyList<(DbClaimPayment claimPayment,bool hasEob)> ListPayments { get; private set; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public InsurancePaymentListData(InsurancePaymentListQuestion insurancePaymentListQuestion,JsonObject jsonObject):base(ApiOperations.ListInsurancePayments) {
			Question=insurancePaymentListQuestion;
			ListPayments=ReadPayments(jsonObject);
			_dateNext=ReadNextOlder(jsonObject,insurancePaymentListQuestion.DateBefore);
		}

		private List<(DbClaimPayment,bool)> ReadPayments(JsonObject jsonObject) {
			return ReadList(jsonObject,"Items").Select(x => (ReadRow<DbClaimPayment>(x),ReadFacts<bool>(Need(x,"HasEob"),"HasEob"))).ToList();
		}

		public bool IsOlderLeft => _dateNext.Year>1;

		public InsurancePaymentListQuestion MakeQuestionForOlder() {
			return Question.MakeForOlder(_dateNext);
		}

		public void AddOlder(InsurancePaymentListQuestion questionOlder,JsonObject jsonObject) {
			DateTime dateNext=ReadNextOlder(jsonObject,questionOlder.DateBefore);
			ListPayments=ReadPayments(jsonObject).Concat(ListPayments).ToList();
			_dateNext=dateNext;
		}
	}
	#endregion The payments of some days

	#region The claims that are on no payment
	///<summary>The question for the claims that could be put on an insurance payment. Two are equal when they ask the same. A patient's name and a claim's identifier are never in it: they would be in the
	///address. The window looks for them in what it has.</summary>
	public sealed class OutstandingClaimsQuestion:IApiScreenAsked,IEquatable<OutstandingClaimsQuestion> {
		private const int MAX_CARRIER=255;
		///<summary>Only carriers with this in their name. "": all.</summary>
		public string CarrierName { get; }
		///<summary>For the older ones alone: with a day of service before this one. Year 1 for the first question.</summary>
		public DateTime DateBefore { get; private set; }

		public OutstandingClaimsQuestion(string carrierName) {
			CarrierName=carrierName.Length>MAX_CARRIER ? carrierName.Substring(0,MAX_CARRIER) : carrierName;
		}

		public OutstandingClaimsQuestion MakeForOlder(DateTime dateBefore) {
			return new OutstandingClaimsQuestion(CarrierName) { DateBefore=dateBefore };
		}

		private KeyValuePair<string,string>[] ToParameters() {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>>();
			if(CarrierName!="") {
				listParameters.Add(KeyValuePair.Create("CarrierName",CarrierName));
			}
			if(DateBefore.Year>1) {
				listParameters.Add(KeyValuePair.Create("ItemsBefore",AppointmentCalls.ToDate(DateBefore)));
			}
			return listParameters.ToArray();
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.ListOutstandingClaims) { Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		///<summary>Whose claims they are the answer says (Covers).</summary>
		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(ToParameters());
		}

		public bool Equals(OutstandingClaimsQuestion? other) {
			return other!=null && CarrierName==other.CarrierName && DateBefore==other.DateBefore;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as OutstandingClaimsQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(CarrierName,DateBefore);
		}
	}

	///<summary>An answer, made off the window's thread; afterwards only one thread uses it.</summary>
	public sealed class OutstandingClaimsData:InsurancePaymentAnswer,IApiPagedData<OutstandingClaimsQuestion> {
		private DateTime _dateNext;
		public OutstandingClaimsQuestion Question { get; }
		///<summary>In the order of Claims.GetOutstandingClaims: the carriers whose name begins with what was asked for first.</summary>
		public IReadOnlyList<DbClaimPaySplit> ListClaims { get; private set; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public OutstandingClaimsData(OutstandingClaimsQuestion outstandingClaimsQuestion,JsonObject jsonObject):base(ApiOperations.ListOutstandingClaims) {
			Question=outstandingClaimsQuestion;
			ListClaims=Sort(ReadClaims(jsonObject));
			_dateNext=ReadNextOlder(jsonObject,outstandingClaimsQuestion.DateBefore);
		}

		private IEnumerable<DbClaimPaySplit> ReadClaims(JsonObject jsonObject) {
			return ReadFacts<List<ClaimPaySplit>>(Need(jsonObject,"Items"),"Items").Select(MakeSplit);
		}

		private List<DbClaimPaySplit> Sort(IEnumerable<DbClaimPaySplit> listClaimPaySplits) {
			return listClaimPaySplits.OrderByDescending(x => x.Carrier.StartsWith(Question.CarrierName,StringComparison.CurrentCultureIgnoreCase)).ThenBy(x => x.Carrier).ThenBy(x => x.PatName)
				.ThenBy(x => x.ClaimNum).ToList();
		}

		public bool IsOlderLeft => _dateNext.Year>1;

		public OutstandingClaimsQuestion MakeQuestionForOlder() {
			return Question.MakeForOlder(_dateNext);
		}

		public void AddOlder(OutstandingClaimsQuestion questionOlder,JsonObject jsonObject) {
			DateTime dateNext=ReadNextOlder(jsonObject,questionOlder.DateBefore);
			ListClaims=Sort(ListClaims.Concat(ReadClaims(jsonObject)));
			_dateNext=dateNext;
		}
	}
	#endregion The claims that are on no payment
}
