// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): the two lists of Insurance Claims through the OpenPMS API: the claims that wait to be sent (getClaimsToSend) and what was sent and received
// (getClaimHistory). The answers are made into what Claims.GetQueueList and Etranss.RefreshHistory read from the database, so that the window fills itself the same either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Eclaims;
using DbEtransType=OpenPmsDentalBusiness.EtransType;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	#region The claims that wait
	///<summary>All of them, of every clinic that the user may see: the window filters. Two are equal.</summary>
	public sealed class ClaimsToSendQuestion:IApiScreenAsked,IEquatable<ClaimsToSendQuestion> {
		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetClaimsToSend);
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		///<summary>Whose claims they are the answer says (Covers).</summary>
		public ApiScreenScope ToScope() {
			return new ApiScreenScope().WithRequest(Array.Empty<string>());
		}

		public bool Equals(ClaimsToSendQuestion? other) {
			return other!=null;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ClaimsToSendQuestion);
		}

		public override int GetHashCode() {
			return 0;
		}
	}

	public sealed class ClaimsToSendData:ClaimAnswer {
		public const string TextNotValidated="(validated when sending)";

		///<summary>As Claims.GetQueueList reads them, in its order. MissingData is null: what a claim is missing is not in the answer.</summary>
		public IReadOnlyList<ClaimSendQueueItem> ListItems { get; }
		///<summary>Those that are being sent or may have gone.</summary>
		public Dictionary<long,LegacyOpenClaim> DictOpen { get; }=new Dictionary<long,LegacyOpenClaim>();

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public ClaimsToSendData(JsonObject jsonObject):base(ApiOperations.GetClaimsToSend) {
			List<ClaimSendQueueItem> listItems=new List<ClaimSendQueueItem>();
			foreach(ClaimToSend claimToSend in ReadFacts<List<ClaimToSend>>(Need(jsonObject,"Items"),"Items")) {
				listItems.Add(MakeItem(claimToSend));
				LegacyOpenClaim? legacyOpenClaim=LegacyOpenSends.MakeOfClaim(claimToSend.ClaimNum,claimToSend.LegacySend);
				if(legacyOpenClaim!=null) {
					DictOpen[claimToSend.ClaimNum]=legacyOpenClaim;
				}
			}
			ListItems=listItems;
			foreach(JsonNode? jsonNodeItem in jsonObject["Items"]!.AsArray()) {//STAND-IN: until the API client's ClaimToSend has Validation
				if(jsonNodeItem?["Validation"] is JsonObject jsonObjectValidation) {
					ClaimValidation claimValidation=ReadFacts<ClaimValidation>(jsonObjectValidation,"Items.Validation");
					listItems.FindAll(x => x.ClaimNum==claimValidation.ClaimNum).ForEach(x => x.ClaimValidationOfRow=claimValidation);
				}
			}
		}

		private ClaimSendQueueItem MakeItem(ClaimToSend claimToSend) {
			return new ClaimSendQueueItem {
				ClaimNum=claimToSend.ClaimNum,
				PatNum=claimToSend.PatNum??0,
				PatName=claimToSend.PatName,
				ClaimStatus=claimToSend.ClaimStatus,
				DateService=ToDateTime(claimToSend.DateService),
				Carrier=claimToSend.CarrierName,
				CarrierNum=claimToSend.CarrierNum??0,
				ClinicNum=claimToSend.ClinicNum??0,
				ProvTreat=claimToSend.ProvTreat??0,
				MedType=(EnumClaimMedType)(ApiRowTables._enumEnumClaimMedType.GetValue(claimToSend.MedType)??throw MakeInvalid("MedType")),
				NoSendElect=(NoSendElectType)(ApiRowTables._enumNoSendElectType.GetValue(claimToSend.NoSendElect)??throw MakeInvalid("NoSendElect")),
				ClearinghouseNum=claimToSend.ClearinghouseNum??0,
				Ordinal=claimToSend.Ordinal,
				CustomTracking=claimToSend.CustomTracking??0,
				HasIcd9=claimToSend.HasIcd9,
				ProcedureCodeString=string.Join(", ",claimToSend.ProcCodes),
				SecDateTEdit=claimToSend.SecDateTEdit==null ? DateTime.MinValue : PracticeClock.FromApi(claimToSend.SecDateTEdit.Value),
				Warnings=claimToSend.UnconfirmedSend==null ? null : UnconfirmedSends.GetWarning(PracticeClock.FromApi(claimToSend.UnconfirmedSend.Value)),
			};
		}

		///<summary>The new list for the window, with what the checks found on the claims that nobody changed since. A claim that was changed is as one that was not checked yet.</summary>
		public ClaimSendQueueItem[] TakeOver(IEnumerable<ClaimSendQueueItem> listItemsShown) {
			Dictionary<long,ClaimSendQueueItem> dictShown=listItemsShown.GroupBy(x => x.ClaimNum).ToDictionary(x => x.Key,x => x.First());
			return ListItems.Select(x => {
				ClaimSendQueueItem item=x.Copy();
				if(!dictShown.TryGetValue(x.ClaimNum,out ClaimSendQueueItem? itemShown) || itemShown.SecDateTEdit!=x.SecDateTEdit || itemShown.MissingData==null) {
					item.MissingData=TextNotValidated;
					return item;
				}
				item.MissingData=itemShown.MissingData;
				item.IsValid=itemShown.IsValid;
				item.ListFindings=itemShown.ListFindings;
				item.ErrorsPreventingSave=itemShown.ErrorsPreventingSave;
				string warnings=UnconfirmedSends.RemoveWarning(itemShown.Warnings);//whether it may have gone is as the answer says
				item.Warnings=string.IsNullOrEmpty(item.Warnings) ? warnings : item.Warnings+(warnings=="" ? "" : ", "+warnings);
				return item;
			}).ToArray();
		}
	}

	///<summary>CLICKS: what Edit Claim's Save of a claim that waits to be sent needs right after it, in the save's own answer: the claim's row and what the check found.</summary>
	public sealed class ClaimToSendOfSave {
		///<summary>Null: the save did not bring it, and it is asked for as before.</summary>
		public ClaimSendQueueItem? Item { get; private set; }

		///<summary>Null: the server cannot, or the program checks the claims itself. Throws ApiException.</summary>
		internal ApiNamedScreen? GetNamed(long claimNum) {
			Item=null;
			if(!ApiOperations.SaveClaimEdit.Screens.Contains(ApiOperations.GetClaimsToSend.OperationId) || !ApiClaims.IsCheckingTheClaims() || !ApiClaims.IsToSendValidationServed()) {
				return null;
			}
			return ApiNamedScreen.Of(new ApiCall(ApiOperations.GetClaimsToSend) { Query=new[] {//STAND-IN: the parameters are of our own until the API client has them
				KeyValuePair.Create("ClaimNums",claimNum.ToString(CultureInfo.InvariantCulture)),KeyValuePair.Create("Parts","Validation") } },typeof(JsonObject));
		}

		///<summary>The save is done, whatever is wrong with this.</summary>
		internal void Take(ApiNamedScreenAnswer? apiNamedScreenAnswer,long claimNum) {
			if(apiNamedScreenAnswer==null || apiNamedScreenAnswer.Outcome!=ApiNamedScreenOutcome.There) {
				return;
			}
			try {
				Item=new ClaimsToSendData(apiNamedScreenAnswer.GetValue<JsonObject>()).ListItems.FirstOrDefault(x => x.ClaimNum==claimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLICKS: the row of claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" that came with its save cannot be read: "+ex.ToLogLine());
			}
		}
	}
	#endregion The claims that wait

	#region The history
	///<summary>Two are equal when they ask the same.</summary>
	public sealed class ClaimHistoryQuestion:IApiScreenAsked,IEquatable<ClaimHistoryQuestion> {
		private const string FORMAT_DAY="yyyy-MM-dd";
		public DateTime DateFrom { get; }
		public DateTime DateTo { get; }
		private readonly string _types;
		private readonly DateTime? _dateBefore;

		///<param name="listEtransTypes">At least one.</param>
		///<param name="dateBefore">ItemsNext of the answer before: the older ones.</param>
		public ClaimHistoryQuestion(DateTime dateFrom,DateTime dateTo,IEnumerable<DbEtransType> listEtransTypes,DateTime? dateBefore=null):this(dateFrom,dateTo,
			string.Join(",",listEtransTypes.Select(x => ApiRowTables._enumEtransType.GetName((long)x)??throw new ArgumentException("The specification has no transaction type "+(int)x+"."))),dateBefore)
		{
		}

		private ClaimHistoryQuestion(DateTime dateFrom,DateTime dateTo,string types,DateTime? dateBefore) {
			DateFrom=dateFrom.Date;
			DateTo=dateTo.Date;
			_types=types;
			_dateBefore=dateBefore?.Date;
		}

		public ClaimHistoryQuestion Before(DateTime date) {
			return new ClaimHistoryQuestion(DateFrom,DateTo,_types,date);
		}

		private static string ToText(DateTime date) {
			return date.ToString(FORMAT_DAY,CultureInfo.InvariantCulture);
		}

		public ApiCall MakeCall() {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
				KeyValuePair.Create("DateFrom",ToText(DateFrom)),KeyValuePair.Create("DateTo",ToText(DateTo)),KeyValuePair.Create("Types",_types)
			};
			if(_dateBefore!=null) {
				listQuery.Add(KeyValuePair.Create("ItemsBefore",ToText(_dateBefore.Value)));
			}
			return new ApiCall(ApiOperations.GetClaimHistory) { Query=listQuery };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope().WithRequest(MakeCall().Query!.Select(x => x.Key));
		}

		public bool Equals(ClaimHistoryQuestion? other) {
			return other!=null && DateFrom==other.DateFrom && DateTo==other.DateTo && _types==other._types && _dateBefore==other._dateBefore;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ClaimHistoryQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(DateFrom,DateTo,_types,_dateBefore);
		}
	}

	///<summary>The newest transactions of the days asked for, or those before a day.</summary>
	public sealed class ClaimHistoryData:ClaimAnswer {
		private static readonly string[] _arrayColumns=new[] { "PatName","CarrierName","Clearinghouse","DateTimeTrans","OfficeSequenceNumber","CarrierTransCounter","Etype","ClaimNum","EtransNum","AckCode","Note",
			"EtransMessageTextNum","TranSetId835","UserNum","PatNum" };
		public ClaimHistoryQuestion Question { get; }
		///<summary>The oldest first.</summary>
		public IReadOnlyList<ClaimHistoryItem> ListItems { get; }
		///<summary>There are older ones, of the days before this one. Null: there are none.</summary>
		public DateTime? DateNext { get; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public ClaimHistoryData(ClaimHistoryQuestion claimHistoryQuestion,JsonObject jsonObject):base(ApiOperations.GetClaimHistory) {
			Question=claimHistoryQuestion;
			ListItems=ReadFacts<List<ClaimHistoryItem>>(Need(jsonObject,"Items"),"Items");
			DateTime dateNext=ReadDate(jsonObject,"ItemsNext");
			DateNext=dateNext==DateTime.MinValue ? (DateTime?)null : dateNext;
		}

		///<summary>As Etranss.RefreshHistory makes it.</summary>
		public static DataTable MakeTable(IEnumerable<ClaimHistoryItem> listItems) {
			DataTable table=new DataTable();
			foreach(string column in _arrayColumns) {
				table.Columns.Add(column);
			}
			foreach(ClaimHistoryItem item in listItems) {
				table.Rows.Add(item.PatName,item.CarrierName,item.Clearinghouse,
					item.DateTimeTrans==null ? "" : PracticeClock.FromApi(item.DateTimeTrans.Value).ToString(CultureInfo.CurrentCulture),//read again with the same culture, as what the database gives
					ToText(item.OfficeSequenceNumber),ToText(item.CarrierTransCounter),
					ToText(ApiRowTables._enumEtransType.GetValue(item.Etype)??ApiRowColumn.UnknownNumber),//a type that this build does not know is shown all the same
					ToText(item.ClaimNum??0),ToText(item.EtransNum),item.AckCode,item.Note,ToText(item.EtransMessageTextNum??0),item.TranSetId835,ToText(item.UserNum??0),ToText(item.PatNum??0));
			}
			return Etranss.MakeHistory(table);
		}

		private static string ToText(long number) {
			return number.ToString(CultureInfo.InvariantCulture);
		}
	}

	///<summary>The history as the window shows it: the newest transactions, which follow the events, and before them the older ones that somebody asked for.</summary>
	public sealed class ClaimHistoryList {
		private ClaimHistoryData? _claimHistoryData;
		///<summary>The oldest first.</summary>
		private readonly List<ClaimHistoryData> _listOlder=new List<ClaimHistoryData>();

		///<summary>Null: everything of the days asked for is shown.</summary>
		public DateTime? DateNext => _listOlder.Count>0 ? _listOlder[0].DateNext : _claimHistoryData?.DateNext;

		public IEnumerable<ClaimHistoryItem> GetItems() {
			return _listOlder.SelectMany(x => x.ListItems).Concat(_claimHistoryData?.ListItems??Array.Empty<ClaimHistoryItem>());
		}

		///<summary>The older ones stay only when they still follow without a gap.</summary>
		public void Take(ClaimHistoryData claimHistoryData) {
			if(_claimHistoryData==null || !_claimHistoryData.Question.Equals(claimHistoryData.Question) || _claimHistoryData.DateNext!=claimHistoryData.DateNext) {
				_listOlder.Clear();
			}
			_claimHistoryData=claimHistoryData;
		}

		///<summary>The question for those before what is shown. Null: there are none.</summary>
		public ClaimHistoryQuestion? GetQuestionOlder() {
			return DateNext==null ? null : _claimHistoryData!.Question.Before(DateNext.Value);
		}

		///<summary>False: something else is shown by now, and nothing was added.</summary>
		public bool TakeOlder(ClaimHistoryData claimHistoryData) {
			if(!claimHistoryData.Question.Equals(GetQuestionOlder())) {
				return false;
			}
			_listOlder.Insert(0,claimHistoryData);
			return true;
		}

		///<summary>After a change of one's own, which may be of one of them.</summary>
		public void ForgetOlder() {
			_listOlder.Clear();
		}
	}
	#endregion The history

	///<summary>For callers that wait for the answer. Throws ApiException.</summary>
	public static class ClaimListReads {
		private const int CLAIMS_OF_QUESTION=1000;
		public static bool IsReadByNumbers() {
			return ClaimReads.IsOn();
		}

		///<summary>These claims as Claims.GetQueueList has them, whatever their status, for whoever may see a claim.</summary>
		public static List<ClaimSendQueueItem> ReadByNumbers(IEnumerable<long> enumerableClaimNums) {
			List<ClaimSendQueueItem> listItems=new List<ClaimSendQueueItem>();
			foreach(long[] arrayClaimNums in enumerableClaimNums.Where(x => x>0).Distinct().Chunk(CLAIMS_OF_QUESTION)) {
				listItems.AddRange(new ClaimsToSendData(SetupLists.SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetClaimsToSend) {
					Query=new[] { KeyValuePair.Create("ClaimNums",string.Join(",",arrayClaimNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))) } }).Value!).ListItems);
			}
			return listItems;
		}

		public static ClaimsToSendData ReadToSend() {
			return new ClaimsToSendData(SetupLists.SetupListCalls.Send<JsonObject>(new ClaimsToSendQuestion().MakeCall()).Value!);
		}

		public static ClaimHistoryData ReadHistory(ClaimHistoryQuestion claimHistoryQuestion) {
			return new ClaimHistoryData(claimHistoryQuestion,SetupLists.SetupListCalls.Send<JsonObject>(claimHistoryQuestion.MakeCall()).Value!);
		}
	}
}
