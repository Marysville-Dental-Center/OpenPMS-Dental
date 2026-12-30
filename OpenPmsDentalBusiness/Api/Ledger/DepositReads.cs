// READS-INSPAY (docs/port-notes/READS-INSPAY.md; what the answers have: READS-DEPOSITS.md): the deposits, one of them with its payments, and the payments that a new one is made of, from getDepositList,
// getDepositWhole and getNewDepositEdit, as the rows that the windows read from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using DbClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using DbDeposit=OpenPmsDentalBusiness.Deposit;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPayment=OpenPmsDentalBusiness.Payment;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class DepositReads {
		///<summary>Whether this build reads the deposits through the API, answered without the API. They belong to the ledger.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Ledger);
		}

		///<summary>For a caller that waits for the answer: the slip that is printed. Throws ApiException, also when there is no such deposit any more.</summary>
		public static DepositData Read(long depositNum) {
			DepositQuestion depositQuestion=new DepositQuestion(depositNum);
			return new DepositData(depositQuestion,SetupLists.SetupListCalls.Send<JsonObject>(depositQuestion.MakeCall()).Value!);
		}

		internal static string ToText(IEnumerable<long> listNums) {
			return string.Join(",",listNums.Select(x => x.ToString(CultureInfo.InvariantCulture)));
		}
	}

	///<summary>The payments of a deposit as its window and its slip show them; other columns of the rows are empty.</summary>
	public abstract class DepositAnswer:ClaimAnswer {
		private Dictionary<long,DbPatient> _dictPatients=new Dictionary<long,DbPatient>();
		///<summary>By date, then number.</summary>
		public IReadOnlyList<DbPayment> ListPayments { get; private set; }=new List<DbPayment>();
		///<summary>By date, then number.</summary>
		public IReadOnlyList<DbClaimPayment> ListClaimPayments { get; private set; }=new List<DbClaimPayment>();

		private protected DepositAnswer(ApiOperation apiOperation):base(apiOperation) {
		}

		///<summary>"Last, first" with the middle name, as Patient.GetNameLF. "" for a patient who is not there any more: the payment is shown all the same, as from the database.</summary>
		public string GetPatientName(long patNum) {
			return _dictPatients.TryGetValue(patNum,out DbPatient? patient) ? patient.GetNameLF() : "";
		}

		private protected void ReadPayments(JsonObject jsonObject) {
			_dictPatients=ReadPeople(jsonObject).ToDictionary(x => x.PatNum);
			ListPayments=ReadFacts<List<DepositPayment>>(Need(jsonObject,"Payments"),"Payments").Select(x => new DbPayment { PayNum=x.PayNum,PayAmt=(double)x.PayAmt,PatNum=x.PatNum??throw MakeInvalid("PatNum"),
				PayDate=ToDateTime(x.PayDate),PayType=x.PayType??throw MakeInvalid("PayType"),CheckNum=x.CheckNum??throw MakeInvalid("CheckNum"),BankBranch=x.BankBranch??throw MakeInvalid("BankBranch"),
				ClinicNum=x.ClinicNum??0 }).ToList();
			ListClaimPayments=ReadFacts<List<DepositClaimPayment>>(Need(jsonObject,"ClaimPayments"),"ClaimPayments").Select(x => new DbClaimPayment { ClaimPaymentNum=x.ClaimPaymentNum,CheckAmt=(double)x.CheckAmt,
				CheckDate=ToDateTime(x.CheckDate),CarrierName=x.CarrierName??throw MakeInvalid("CarrierName"),PayType=x.PayType??throw MakeInvalid("PayType"),CheckNum=x.CheckNum??throw MakeInvalid("CheckNum"),
				BankBranch=x.BankBranch??throw MakeInvalid("BankBranch"),ClinicNum=x.ClinicNum??0 }).ToList();
		}
	}

	#region One deposit
	///<summary>The question for one deposit. Two are equal when they ask the same.</summary>
	public sealed class DepositQuestion:IApiScreenAsked,IEquatable<DepositQuestion> {
		public long DepositNum { get; }

		public DepositQuestion(long depositNum) {
			DepositNum=depositNum;
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetDepositWhole) { PathValues=new Dictionary<string,long> { [nameof(DepositNum)]=DepositNum } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(new KeyValuePair<string,string>[0],DepositNum);
		}

		public bool Equals(DepositQuestion? other) {
			return other!=null && DepositNum==other.DepositNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as DepositQuestion);
		}

		public override int GetHashCode() {
			return DepositNum.GetHashCode();
		}
	}

	///<summary>An answer, made off the window's thread. All payments of the deposit are in it, whatever their clinic and type.</summary>
	public sealed class DepositData:DepositAnswer {
		///<summary>A copy of it is the window's to change.</summary>
		public DbDeposit Deposit { get; }
		///<summary>Its accounting transaction; 0: none.</summary>
		public long TransactionNum { get; }
		///<summary>The account it was deposited into; 0: none.</summary>
		public long AccountNum { get; }
		///<summary>Of the transaction's entry on that account.</summary>
		public DateTime DateAccounting { get; }
		public double AccountingAmt { get; }

		///<summary>Throws ApiException when something is missing or cannot be read: missing is not empty.</summary>
		public DepositData(DepositQuestion depositQuestion,JsonObject jsonObject):base(ApiOperations.GetDepositWhole) {
			Deposit=ReadRow<DbDeposit>((Need(jsonObject,"Deposit") as JsonObject)??throw MakeInvalid("Deposit"));
			if(Deposit.DepositNum!=depositQuestion.DepositNum) {
				throw MakeInvalid("Deposit");
			}
			ReadPayments(jsonObject);
			TransactionNum=ReadKey(jsonObject,"TransactionNum");
			AccountNum=ReadKey(jsonObject,"AccountNum");
			DateAccounting=ReadDate(jsonObject,"AccountingDate");
			JsonValue? jsonValue=NeedValueOrNull(jsonObject,"AccountingAmt");
			AccountingAmt=jsonValue==null ? 0 : (double)ReadFacts<decimal>(jsonValue,"AccountingAmt");
		}
	}
	#endregion One deposit

	#region A new deposit
	///<summary>The question for the payments that can be put on a new deposit. Two are equal when they ask the same.</summary>
	public sealed class NewDepositQuestion:IApiScreenAsked,IEquatable<NewDepositQuestion> {
		private readonly string _payTypes;
		private readonly string _insPayTypes;
		public DateTime DateFrom { get; }
		///<summary>0: of all clinics that the user may use, and of none.</summary>
		public long ClinicNum { get; }
		///<summary>The slip that was printed already, whose payments are among the others; 0: none.</summary>
		public long DepositNum { get; }

		///<summary>listPayTypes, listInsPayTypes: none for every type, as the operation has it.</summary>
		public NewDepositQuestion(DateTime dateFrom,long clinicNum,long depositNum,List<long> listPayTypes,List<long> listInsPayTypes) {
			DateFrom=dateFrom.Date;
			ClinicNum=clinicNum;
			DepositNum=depositNum;
			_payTypes=DepositReads.ToText(listPayTypes);
			_insPayTypes=DepositReads.ToText(listInsPayTypes);
		}

		private KeyValuePair<string,string>[] ToParameters() {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>> { KeyValuePair.Create("DateFrom",AppointmentCalls.ToDate(DateFrom)) };
			void Add(string name,string value) {
				if(value!="" && value!="0") {
					listParameters.Add(KeyValuePair.Create(name,value));
				}
			}
			Add("ClinicNum",POut.Long(ClinicNum));
			Add("DepositNum",POut.Long(DepositNum));
			Add("PayTypes",_payTypes);
			Add("InsPayTypes",_insPayTypes);
			return listParameters.ToArray();
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetNewDepositEdit) { Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(ToParameters());
		}

		public bool Equals(NewDepositQuestion? other) {
			return other!=null && ToParameters().SequenceEqual(other.ToParameters());
		}

		public override bool Equals(object? obj) {
			return Equals(obj as NewDepositQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(DateFrom,ClinicNum,DepositNum,_payTypes,_insPayTypes);
		}
	}

	///<summary>An answer, made off the window's thread.</summary>
	public sealed class NewDepositData:DepositAnswer {
		///<summary>What the slip begins with: the number of the clinic that was asked for, else the practice's. The lists in memory that come from the API don't have it.</summary>
		public string BankAccountInfo { get; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public NewDepositData(JsonObject jsonObject):base(ApiOperations.GetNewDepositEdit) {
			BankAccountInfo=ReadFacts<string>(Need(jsonObject,"BankAccountInfo"),"BankAccountInfo");
			ReadPayments(jsonObject);
		}
	}
	#endregion A new deposit

	#region The list
	///<summary>The question for the deposits. Two are equal when they ask the same.</summary>
	public sealed class DepositListQuestion:IApiScreenAsked,IEquatable<DepositListQuestion> {
		private readonly string _clinicNums;
		///<summary>Only those without an accounting transaction.</summary>
		public bool IsUnattached { get; }
		///<summary>For the older ones alone: those before this day. Year 1 for the first question.</summary>
		public DateTime DateBefore { get; private set; }

		///<param name="listClinicNums">With a payment of one of these, 0 for a payment without a clinic. Null: of all clinics that the user may use, and of none.</param>
		public DepositListQuestion(List<long>? listClinicNums,bool isUnattached):this(listClinicNums==null ? "" : DepositReads.ToText(listClinicNums.Distinct().OrderBy(x => x)),isUnattached) {
		}

		private DepositListQuestion(string clinicNums,bool isUnattached) {
			_clinicNums=clinicNums;
			IsUnattached=isUnattached;
		}

		public DepositListQuestion MakeForOlder(DateTime dateBefore) {
			return new DepositListQuestion(_clinicNums,IsUnattached) { DateBefore=dateBefore };
		}

		private KeyValuePair<string,string>[] ToParameters() {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>>();
			if(_clinicNums!="") {
				listParameters.Add(KeyValuePair.Create("ClinicNums",_clinicNums));
			}
			if(IsUnattached) {
				listParameters.Add(KeyValuePair.Create("Unattached","true"));
			}
			if(DateBefore.Year>1) {
				listParameters.Add(KeyValuePair.Create("ItemsBefore",AppointmentCalls.ToDate(DateBefore)));
			}
			return listParameters.ToArray();
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetDepositList) { Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(ToParameters());
		}

		public bool Equals(DepositListQuestion? other) {
			return other!=null && _clinicNums==other._clinicNums && IsUnattached==other.IsUnattached && DateBefore==other.DateBefore;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as DepositListQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(_clinicNums,IsUnattached,DateBefore);
		}
	}

	///<summary>An answer, made off the window's thread; afterwards only one thread uses it.</summary>
	public sealed class DepositListData:InsurancePaymentAnswer,IApiPagedData<DepositListQuestion> {
		private DateTime _dateNext;
		private readonly Dictionary<long,string> _dictQuickBooksStates=new Dictionary<long,string>();
		public DepositListQuestion Question { get; }
		///<summary>The oldest first, with ClinicAbbr as Deposits.GetForClinics has it.</summary>
		public IReadOnlyList<DbDeposit> ListDeposits { get; private set; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public DepositListData(DepositListQuestion depositListQuestion,JsonObject jsonObject):base(ApiOperations.GetDepositList) {
			Question=depositListQuestion;
			ListDeposits=ReadDeposits(jsonObject);
			_dateNext=ReadNextOlder(jsonObject,depositListQuestion.DateBefore);
		}

		private List<DbDeposit> ReadDeposits(JsonObject jsonObject) {
			return ReadList(jsonObject,"Items").Select(x => {
				DbDeposit deposit=ReadRow<DbDeposit>(x);
				List<long> listClinicNums=ReadFacts<List<long>>(Need(x,"ClinicNums"),"ClinicNums");
				if(x["QuickBooksOnlineState"] is JsonNode jsonNodeState) {
					_dictQuickBooksStates[deposit.DepositNum]=ReadFacts<string>(jsonNodeState,"QuickBooksOnlineState");
				}
				deposit.ClinicAbbr=listClinicNums.Count==0 ? "" : listClinicNums.Count>1 ? "("+listClinicNums.Count+")" : listClinicNums[0]==0 ? "(None)" : Clinics.GetAbbr(listClinicNums[0]);
				return deposit;
			}).ToList();
		}

		///<summary>What became of the last send to QuickBooks Online, by DepositNum: only of deposits where it is under way or in doubt.</summary>
		public IReadOnlyDictionary<long,QuickBooksOnlineOutcome> GetUnsettled() {
			return _dictQuickBooksStates.Select(x => (x.Key,Outcome:QuickBooksOnlineSends.GetOutcome(x.Value))).Where(x => x.Outcome==QuickBooksOnlineOutcome.Sending || x.Outcome==QuickBooksOnlineOutcome.InDoubt)
				.ToDictionary(x => x.Key,x => x.Outcome);
		}

		public bool IsOlderLeft => _dateNext.Year>1;

		public DepositListQuestion MakeQuestionForOlder() {
			return Question.MakeForOlder(_dateNext);
		}

		public void AddOlder(DepositListQuestion questionOlder,JsonObject jsonObject) {
			DateTime dateNext=ReadNextOlder(jsonObject,questionOlder.DateBefore);
			ListDeposits=ReadDeposits(jsonObject).Concat(ListDeposits).ToList();
			_dateNext=dateNext;
		}
	}
	#endregion The list
}
