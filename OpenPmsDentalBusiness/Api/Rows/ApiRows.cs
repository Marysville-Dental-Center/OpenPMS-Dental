// API-ROWS (docs/specs/api-rows.md, section 3): the one adapter for plain saves through the OpenPMS API: a row added, changed or deleted, a list
// saved whole, for every table tools/api-client/rows.txt describes. The API checks, writes the security log and sends the refresh signal, so the
// business class returns before its own. Reading is in ApiRowReads.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>Plain saves through the signed-in user's session (ApiConnection), by the class of the row (ApiRowTables). The business methods call these
	///once ApiRouting.IsRouted is true for their area. Each throws ApiException (ApiPreconditionFailedException for someone else's change,
	///ApiInUseException, ApiForbiddenException, ...), and ArgumentException or InvalidOperationException, before anything is sent, for a save the
	///API could not store as the program means it.</summary>
	public static partial class ApiRows {
		///<summary>Tests only: the session the calls go through (one to the fake API). Null in the program, which uses ApiConnection's.</summary>
		public static Func<ApiSession>? FuncGetSessionOverride { get; set; }

		private static ApiRowAdapter<T> For<T>() where T:TableBase {
			return new ApiRowAdapter<T>(ApiRowTables.Get(typeof(T)),FuncGetSessionOverride??ApiConnection.GetSession);
		}

		///<summary>Adds the row; its new key is put into it and returned. isOfClick: a click makes the row, so that the same click after a lost answer has another one: the same content, sent as the next save within a
		///few minutes, is then taken for the same row (ApiKeptSaves.Get).</summary>
		public static long Insert<T>(T row,bool isOfClick=false) where T:TableBase {
			return For<T>().Insert(row,null,isOfClick);
		}

		///<summary>Saves what differs between the row and the one the window loaded, unless someone else changed the row since. Returns whether anything
		///differed.</summary>
		public static bool Update<T>(T rowNew,T rowOld) where T:TableBase {
			return For<T>().Update(rowNew,rowOld,null);
		}

		///<summary>extra: members of the request that are no columns of the row. Not sent when nothing differs.</summary>
		public static bool Update<T>(T rowNew,T rowOld,JsonObject? extra) where T:TableBase {
			return For<T>().Update(rowNew,rowOld,extra);
		}

		///<summary>Saves what differs between the row and what the API has now, for a caller that holds no old row: it cannot tell a change made
		///elsewhere. Returns whether anything differed.</summary>
		public static bool Update<T>(T rowNew) where T:TableBase {
			return For<T>().Update(rowNew);
		}

		///<summary>The record's version as it is now.</summary>
		internal static string ReadETag<T>(long num) where T:TableBase {
			return For<T>().ReadETag(num);
		}

		///<summary>The record's version, when it is still as the row; else ApiPreconditionFailedException, as when the API refuses what somebody else changed.</summary>
		internal static string ReadETagAsShown<T>(T row,ApiOperation apiOperation,string what) where T:TableBase {
			return For<T>().ReadETagAsShown(row,apiOperation,what);
		}

		internal static long GetNum<T>(T row) where T:TableBase {
			return (long)(ApiRowValues.FromField(ApiRowTables.Get<T>().FieldKey,row)??0L);
		}

		public static void Delete<T>(T row) where T:TableBase {
			For<T>().Delete(row);
		}

		///<summary>Saves a list whole, unless someone else changed it since listOld was loaded. A row whose key listOld does not have is new, as in
		///Crud.Sync. extra: what the window saves with the list; funcGetItemExtra: what an item asks for beside its columns (null for nothing).
		///The new keys and the places (ItemOrder) are put into listNew's rows. Returns whether anything was saved.</summary>
		public static bool Sync<T>(List<T> listNew,List<T> listOld,JsonObject? extra=null,Func<T,JsonObject?>? funcGetItemExtra=null) where T:TableBase {
			return For<T>().Sync(listNew,listOld,extra,funcGetItemExtra);
		}
	}

	///<summary>ApiRows for one described table and session.</summary>
	public sealed class ApiRowAdapter<T> where T:TableBase {
		private const string ITEMS="Items";
		private readonly ApiRowTable _apiRowTable;
		private readonly Func<ApiSession> _funcGetSession;
		private readonly IReadOnlyList<KeyValuePair<string,string>>? _listQuery;

		///<summary>listQuery: goes with each row that is added, changed or deleted, not with what is read first.</summary>
		public ApiRowAdapter(ApiRowTable apiRowTable,Func<ApiSession> funcGetSession,IReadOnlyList<KeyValuePair<string,string>>? listQuery=null) {
			if(apiRowTable.TypeRow!=typeof(T)) {
				throw new ArgumentException("The description of "+apiRowTable.TypeRow.Name+" is not "+typeof(T).Name+"'s.",nameof(apiRowTable));
			}
			_apiRowTable=apiRowTable;
			_funcGetSession=funcGetSession;
			_listQuery=listQuery;
		}

		#region Rows
		public long Insert(T row) {
			return Insert(row,null);
		}

		///<summary>extra: members of the request that are no columns of the row. isOfClick: ApiRows.Insert.</summary>
		public long Insert(T row,JsonObject? extra,bool isOfClick=false) {
			ApiOperation apiOperation=Require(_apiRowTable.Create,"create");
			CheckNotServed(row,(TableBase)Activator.CreateInstance(_apiRowTable.TypeRow)!);
			JsonObject jsonObjectBody=ToCreate(row,ApiRowUse.Create);
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in extra??new JsonObject()) {
				jsonObjectBody[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
			ApiSession apiSession=_funcGetSession();
			//The key of an earlier try that got no answer goes with the row, also when the row was changed since: had that try reached the API, a new key
			//would add the row twice, while the old one is refused (idempotency_mismatch).
			string signature=isOfClick ? apiOperation.OperationId+" "+jsonObjectBody.ToJsonString() : "";
			ApiKeptSave apiKeptSave=apiSession.KeptSaves.Get(row)??(isOfClick ? apiSession.KeptSaves.Get(new object(),signature) : null)??new ApiKeptSave(signature,"",jsonObjectBody);
			ApiResponse<JsonObject> apiResponse=SendKept(apiSession,row,apiKeptSave,new ApiCall(apiOperation) { Body=jsonObjectBody,Query=_listQuery });
			long key=GetAnswerKey(apiResponse.Value!,apiOperation.OperationId);
			SetKey(row,key);
			apiSession.KeptSaves.Forget(row);
			return key;
		}

		public bool Update(T rowNew,T rowOld,JsonObject? extra=null) {
			ApiOperation apiOperation=Require(_apiRowTable.Update,"update");
			long key=GetKey(rowNew);
			if(key!=GetKey(rowOld)) {
				throw new ArgumentException(typeof(T).Name+": the old row is another row.",nameof(rowOld));
			}
			CheckNotServed(rowNew,rowOld);
			List<ApiRowField> listChanged=GetWritten().Where(x => ApiRowValues.IsChanged(x,rowNew,rowOld)).ToList();
			if(listChanged.Count==0) {
				return false;
			}
			CheckTaken(listChanged,ApiRowUse.Update);
			ApiSession apiSession=_funcGetSession();
			ApiResponse<JsonObject> apiResponse=Read(apiSession,key);
			string operationIdRead=_apiRowTable.Get!.OperationId;
			//A change of a column that is left out of the answer is sent (again): only the API can tell whether it has it.
			if(!listChanged.Exists(x => ApiLeftOut.IsLeftOut(x,apiResponse.Value!)) && IsSameRow(rowNew,apiResponse.Value!,operationIdRead)) {
				return true;//Saved already: this save was sent before and its answer was lost.
			}
			if(!IsSameRow(rowOld,apiResponse.Value!,operationIdRead)) {
				throw MakeChangedElsewhere(apiOperation,"item");
			}
			SendUpdate(apiSession,apiOperation,rowNew,key,listChanged,apiResponse.ETag,extra);
			return true;
		}

		public bool Update(T rowNew) {
			ApiOperation apiOperation=Require(_apiRowTable.Update,"update");
			long key=GetKey(rowNew);
			ApiSession apiSession=_funcGetSession();
			ApiResponse<JsonObject> apiResponse=Read(apiSession,key);
			List<ApiRowField> listChanged=GetWritten().Where(x => ApiLeftOut.IsLeftOut(x,apiResponse.Value!) ? ApiLeftOut.IsChangedByUser(x,rowNew,rowOpened:null)
				: !ApiLeftOut.IsNotKnown(x,rowNew) && !ApiRowValues.IsAsStored(x,rowNew,apiResponse.Value!,_apiRowTable.Get!.OperationId)).ToList();
			//A column the API alone writes can differ because the API changed it since the window opened: it is the API's, not a change to save.
			listChanged.RemoveAll(x => x.Column.Uses==ApiRowUse.None);
			if(listChanged.Count==0) {
				return false;
			}
			CheckTaken(listChanged,ApiRowUse.Update);
			SendUpdate(apiSession,apiOperation,rowNew,key,listChanged,apiResponse.ETag);
			return true;
		}

		public void Delete(T row) {
			ApiOperation apiOperation=Require(_apiRowTable.Delete,"delete");
			long key=GetKey(row);
			ApiSession apiSession=_funcGetSession();
			ApiResponse<JsonObject> apiResponse=Read(apiSession,key);
			apiSession.Send<ApiEmpty>(new ApiCall(apiOperation) { PathValues=PathOf(key),IfMatch=apiResponse.ETag,Query=_listQuery });
		}

		private void SendUpdate(ApiSession apiSession,ApiOperation apiOperation,T rowNew,long key,List<ApiRowField> listChanged,string eTag,JsonObject? extra=null) {
			JsonObject jsonObjectBody=new JsonObject();
			foreach(ApiRowField apiRowField in listChanged) {
				jsonObjectBody[apiRowField.Column.Name]=ToSend(apiRowField,rowNew,apiOperation);
			}
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in extra??new JsonObject()) {
				jsonObjectBody[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
			//The key is kept only for the very same update of the very same state: an update that arrived is seen when the row is read again.
			string signature=jsonObjectBody.ToJsonString();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(rowNew);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature || apiKeptSave.ETag!=eTag) {
				apiKeptSave=new ApiKeptSave(signature,eTag,jsonObjectBody);
			}
			SendKept(apiSession,rowNew,apiKeptSave,new ApiCall(apiOperation) { PathValues=PathOf(key),Body=jsonObjectBody,IfMatch=eTag,Query=_listQuery });
			apiSession.KeptSaves.Forget(rowNew);
		}

		internal string ReadETag(long key) {
			return Read(_funcGetSession(),key).ETag;
		}

		internal string ReadETagAsShown(T row,ApiOperation apiOperation,string what) {
			ApiResponse<JsonObject> apiResponse=Read(_funcGetSession(),GetKey(row));
			return IsSameRow(row,apiResponse.Value!,_apiRowTable.Get!.OperationId) ? apiResponse.ETag : throw MakeChangedElsewhere(apiOperation,what);
		}

		private ApiResponse<JsonObject> Read(ApiSession apiSession,long key) {
			ApiOperation apiOperation=Require(_apiRowTable.Get,"get");
			return CheckETag(apiSession.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=PathOf(key) }),apiOperation);
		}

		private Dictionary<string,long> PathOf(long key) {
			return new Dictionary<string,long> { [_apiRowTable.Key]=key };
		}
		#endregion Rows

		#region The list saved whole
		public bool Sync(List<T> listNew,List<T> listOld,JsonObject? extra,Func<T,JsonObject?>? funcGetItemExtra) {
			ApiOperation apiOperationRead=Require(_apiRowTable.GetAll,"get all");
			ApiOperation apiOperation=Require(_apiRowTable.ReplaceAll,"replace the list");
			CheckExtra(extra,_apiRowTable.ReplaceExtraFields);
			Dictionary<long,T> dictOld=listOld.ToDictionary(GetKey);
			//The rows go in the order the program stores them (the order column of each), since an item's place is its order.
			List<T> listSent=_apiRowTable.PlaceColumn=="" ? listNew.ToList() : listNew.OrderBy(GetPlace).ToList();//stable
			List<JsonObject?> listItemExtras=listSent.Select(x => funcGetItemExtra?.Invoke(x)).ToList();
			listItemExtras.ForEach(x => CheckExtra(x,_apiRowTable.ReplaceItemExtraFields));
			ApiSession apiSession=_funcGetSession();
			string signature=new JsonArray(listSent.Select(x => (JsonNode?)ApiRowValues.ToJson(_apiRowTable,x)).ToArray()).ToJsonString()
				+extra?.ToJsonString()+string.Join("|",listItemExtras.Select(x => x?.ToJsonString()));
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(listNew);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				ApiResponse<JsonObject> apiResponseRead=CheckETag(apiSession.Send<JsonObject>(new ApiCall(apiOperationRead)),apiOperationRead);
				JsonObject? jsonObjectBody=MakeReplace(listSent,listItemExtras,dictOld,extra,apiResponseRead.Value!,apiOperationRead,apiOperation);
				if(jsonObjectBody==null) {
					return false;
				}
				apiKeptSave=new ApiKeptSave(signature,apiResponseRead.ETag,jsonObjectBody);
			}
			//Else the same save again after a lost answer, word for word and with its key: the API replays its answer, or does it now, or refuses it
			//with 412 when it stopped part-way. Reading the list first would show this save's own rows as someone else's change.
			ApiResponse<JsonObject> apiResponse;
			try {
				apiResponse=SendKept(apiSession,listNew,apiKeptSave,new ApiCall(apiOperation) { Body=apiKeptSave.Body,IfMatch=apiKeptSave.ETag });
			}
			catch(ApiPreconditionFailedException ex) {
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,"list");
			}
			TakeKeys(listSent,dictOld,apiResponse.Value!,apiOperation.OperationId);
			apiSession.KeptSaves.Forget(listNew);
			return true;
		}

		///<summary>The body that saves the list, or null when nothing differs. Throws ApiPreconditionFailedException when the API's list is not the one the
		///window loaded.</summary>
		private JsonObject? MakeReplace(List<T> listSent,List<JsonObject?> listItemExtras,Dictionary<long,T> dictOld,JsonObject? extra,JsonObject jsonObjectRead,
			ApiOperation apiOperationRead,ApiOperation apiOperation)
		{
			Dictionary<long,JsonObject> dictApi=new Dictionary<long,JsonObject>();
			foreach(JsonObject jsonObjectRow in GetItems(jsonObjectRead,apiOperationRead.OperationId)) {
				dictApi[GetAnswerKey(jsonObjectRow,apiOperationRead.OperationId)]=jsonObjectRow;
			}
			//The order counts: it is a column of the row (PlaceColumn).
			if(dictApi.Count!=dictOld.Count || dictOld.Any(x => !dictApi.TryGetValue(x.Key,out JsonObject? jsonObjectRow)
				|| !IsSameRow(x.Value,jsonObjectRow,apiOperationRead.OperationId)))
			{
				throw MakeChangedElsewhere(apiOperation,"list");
			}
			bool isChanged=(extra!=null && extra.Count>0) || listItemExtras.Any(x => x!=null && x.Count>0);
			HashSet<long> hashSetKeys=new HashSet<long>();
			JsonArray jsonArrayItems=new JsonArray();
			for(int i=0;i<listSent.Count;i++) {
				T rowNew=listSent[i];
				long key=GetKeyOrZero(rowNew);
				JsonObject jsonObjectItem;
				if(dictOld.TryGetValue(key,out T? rowOld)) {
					if(!hashSetKeys.Add(key)) {
						throw new ArgumentException(typeof(T).Name+": a row is twice in the list.",nameof(listSent));
					}
					jsonObjectItem=ToItem(rowNew,rowOld,dictApi[key],out bool isRowChanged);
					isChanged|=isRowChanged;
				}
				else {
					CheckNotServed(rowNew,(TableBase)Activator.CreateInstance(_apiRowTable.TypeRow)!);
					jsonObjectItem=ToCreate(rowNew,ApiRowUse.Replace);
					isChanged=true;
				}
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in listItemExtras[i]??new JsonObject()) {
					jsonObjectItem[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				jsonArrayItems.Add((JsonNode)jsonObjectItem);
			}
			if(!isChanged && hashSetKeys.Count==dictOld.Count) {
				return null;
			}
			JsonObject jsonObjectBody=new JsonObject { [ITEMS]=jsonArrayItems };
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in extra??new JsonObject()) {
				jsonObjectBody[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
			return jsonObjectBody;
		}

		///<summary>An item for a row the list has: its key and every column an item takes, the unchanged ones exactly as the API answered them (it neither
		///checks nor writes those), and none that is left out of its answer.</summary>
		private JsonObject ToItem(T rowNew,T rowOld,JsonObject jsonObjectRow,out bool isRowChanged) {
			CheckNotServed(rowNew,rowOld);
			List<ApiRowField> listChanged=GetWritten().Where(x => ApiRowValues.IsChanged(x,rowNew,rowOld)).ToList();
			CheckTaken(listChanged.Where(x => x.Column.Name!=_apiRowTable.PlaceColumn),ApiRowUse.Replace);
			isRowChanged=listChanged.Count>0;
			JsonObject jsonObjectItem=new JsonObject { [_apiRowTable.Key]=GetKey(rowNew) };
			foreach(ApiRowField apiRowField in _apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Replace)
				&& (listChanged.Contains(x) || !ApiLeftOut.IsLeftOut(x,jsonObjectRow))))
			{
				jsonObjectItem[apiRowField.Column.Name]=listChanged.Contains(apiRowField) ? ToSend(apiRowField,rowNew,_apiRowTable.ReplaceAll!)
					: jsonObjectRow[apiRowField.Column.Name]?.DeepClone();
			}
			return jsonObjectItem;
		}

		///<summary>Puts the new keys and the places of the answer, which is the list as stored in the order sent, into the rows.</summary>
		private void TakeKeys(List<T> listSent,Dictionary<long,T> dictOld,JsonObject jsonObjectAnswer,string operationId) {
			List<JsonObject> listItems=GetItems(jsonObjectAnswer,operationId);
			List<long> listKeys=listItems.Select(x => GetAnswerKey(x,operationId)).ToList();
			bool isInOrder=listKeys.Count==listSent.Count && listKeys.Distinct().Count()==listKeys.Count;
			for(int i=0;isInOrder && i<listSent.Count;i++) {
				long key=GetKeyOrZero(listSent[i]);
				isInOrder=dictOld.ContainsKey(key) ? listKeys[i]==key : !dictOld.ContainsKey(listKeys[i]);
			}
			if(!isInOrder) {
				throw new ApiException(operationId,200,"invalid_answer","","The list was saved, but the OpenPMS API's answer does not match it. Close the window and open "
					+"it again.");
			}
			ApiRowField? apiRowFieldPlace=_apiRowTable.Fields.FirstOrDefault(x => x.Column.Name==_apiRowTable.PlaceColumn);
			for(int i=0;i<listSent.Count;i++) {
				SetKey(listSent[i],listKeys[i]);
				apiRowFieldPlace?.FieldInfo.SetValue(listSent[i],
					Convert.ChangeType(ApiRowValues.FromAnswer(apiRowFieldPlace,listItems[i],operationId)!,apiRowFieldPlace.FieldInfo.FieldType,
					System.Globalization.CultureInfo.InvariantCulture));
			}
		}

		private long GetPlace(T row) {
			return (long)ApiRowValues.FromField(_apiRowTable.Fields.First(x => x.Column.Name==_apiRowTable.PlaceColumn),row)!;
		}

		private static List<JsonObject> GetItems(JsonObject jsonObject,string operationId) {
			if(!(jsonObject[ITEMS] is JsonArray jsonArray) || jsonArray.Any(x => !(x is JsonObject))) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,ITEMS);
			}
			return jsonArray.Select(x => x!.AsObject()).ToList();
		}

		private void CheckExtra(JsonObject? extra,IReadOnlyList<string> listAllowed) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in extra??new JsonObject()) {
				if(!listAllowed.Contains(keyValuePair.Key,StringComparer.Ordinal)) {
					throw new ArgumentException(_apiRowTable.ReplaceAll+" takes no "+keyValuePair.Key+".",nameof(extra));
				}
			}
		}
		#endregion The list saved whole

		#region Comparing
		///<summary>The columns the program's update writes, which are those a difference counts in: not the key, not a stamp, not a column a routine of its own
		///changes.</summary>
		private IEnumerable<ApiRowField> GetWritten() {
			return _apiRowTable.Fields.Where(x => x.Column.Name!=_apiRowTable.Key && !x.IsStamp && !x.IsExcludedFromUpdate);
		}

		///<summary>The columns a change made elsewhere counts in: those written that the API takes. A column the API alone writes is not overwritten by any
		///save, so its change is no conflict.</summary>
		private IEnumerable<ApiRowField> GetCompared() {
			return GetWritten().Where(x => x.Column.Uses!=ApiRowUse.None);
		}

		private bool IsSameRow(T row,JsonObject jsonObjectRow,string operationId) {
			return GetCompared().All(x => ApiLeftOut.IsNotKnown(x,row) || ApiRowValues.IsAsStored(x,row,jsonObjectRow,operationId));
		}

		///<summary>Someone else changed what the window loaded: refused as the API's own 412 is, with nothing sent.</summary>
		internal static ApiPreconditionFailedException MakeChangedElsewhere(ApiOperation apiOperation,string what) {
			ApiPreconditionFailedException apiPreconditionFailedException=new ApiPreconditionFailedException(apiOperation.OperationId,"changed_elsewhere","",what);
			ApiLog.Write(apiPreconditionFailedException.ToLogLine());
			return apiPreconditionFailedException;
		}

		///<summary>Throws InvalidOperationException when a changed column is one the operation does not take: the program's own update would have saved it, so
		///it must not be dropped in silence. The table then needs an operation of its own for that change.</summary>
		private void CheckTaken(IEnumerable<ApiRowField> enumerableChanged,ApiRowUse apiRowUse) {
			List<string> listNames=enumerableChanged.Where(x => !x.Column.Uses.HasFlag(apiRowUse)).Select(x => x.Column.Name).ToList();
			if(listNames.Count>0) {
				throw new InvalidOperationException(typeof(T).Name+": the OpenPMS API's "+apiRowUse+" does not take the changed "+string.Join(", ",listNames)+".");
			}
		}

		///<summary>The same for the columns the API does not serve at all (rows.txt): compared with the old row, or for a new row with an empty one.</summary>
		private void CheckNotServed(T row,TableBase rowOld) {
			foreach(ApiRowField apiRowField in _apiRowTable.FieldsNotServed) {
				if(!Equals(apiRowField.GetValue(row)??"",apiRowField.GetValue(rowOld)??"")) {
					throw new InvalidOperationException(typeof(T).Name+": the OpenPMS API does not serve the changed "+apiRowField.Column.Name+".");
				}
			}
		}
		#endregion Comparing

		#region Sending
		///<summary>Every column the operation takes for a new row; what an insert stamps is left to the API.</summary>
		private JsonObject ToCreate(T row,ApiRowUse apiRowUse) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in _apiRowTable.Fields) {
				if(apiRowField.Column.Uses.HasFlag(apiRowUse) && !apiRowField.IsStamp && !apiRowField.IsStampOnInsert && !ApiLeftOut.IsNotKnown(apiRowField,row)) {
					jsonObject[apiRowField.Column.Name]=ToSend(apiRowField,row,apiRowUse==ApiRowUse.Replace ? _apiRowTable.ReplaceAll! : _apiRowTable.Create!);
				}
			}
			return jsonObject;
		}

		///<summary>The field's value as it is sent. TEXT-LENGTHS: a text longer than its column is refused here as the API refuses it, with the field and the limit, before anything is
		///sent: the database cut it without a word.</summary>
		private JsonNode? ToSend(ApiRowField apiRowField,T row,ApiOperation apiOperation) {
			if(apiRowField.Column.Kind==ApiRowKind.Text) {
				string? text=(string?)ApiRowValues.FromField(apiRowField,row);
				ColumnWidth? columnWidth=ColumnWidths.Find(_apiRowTable.TableName,apiRowField.Column.Name);
				if(columnWidth!=null && !columnWidth.Fits(text)) {
					ApiException apiException=TextFit.MakeTooLong(apiOperation,columnWidth,text!);
					ApiLog.Write(apiException.ToLogLine());
					throw apiException;
				}
			}
			return ApiRowValues.ToSend(_apiRowTable,apiRowField,row);
		}

		internal static ApiResponse<JsonObject> SendKept(ApiSession apiSession,object saved,ApiKeptSave apiKeptSave,ApiCall apiCall) {
			return ApiKeptSaves.Send<JsonObject>(apiSession,saved,apiKeptSave,apiCall);
		}

		private static ApiOperation Require(ApiOperation? apiOperation,string what) {
			return apiOperation??throw new InvalidOperationException("The OpenPMS API has no operation to "+what+" for "+typeof(T).Name+".");
		}

		private static ApiResponse<JsonObject> CheckETag(ApiResponse<JsonObject> apiResponse,ApiOperation apiOperation) {
			return apiResponse.ETag!="" ? apiResponse : throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
		}

		private long GetAnswerKey(JsonObject jsonObject,string operationId) {
			object? key=ApiRowValues.FromAnswer(_apiRowTable.FieldKey,jsonObject,operationId);
			return key is long keyNum && keyNum>0 ? keyNum : throw ApiRowValues.MakeInvalidAnswer(operationId,_apiRowTable.Key);
		}

		private long GetKeyOrZero(T row) {
			return (long)(ApiRowValues.FromField(_apiRowTable.FieldKey,row)??0L);
		}

		private long GetKey(T row) {
			long key=GetKeyOrZero(row);
			return key>0 ? key : throw new ArgumentException(typeof(T).Name+": the row has no key.",nameof(row));
		}

		private void SetKey(T row,long key) {
			_apiRowTable.FieldKey.FieldInfo.SetValue(row,key);
		}
		#endregion Sending
	}
}
