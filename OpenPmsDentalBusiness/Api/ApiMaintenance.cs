// MAINT-API-1 (docs/specs/maintenance-api.md, section 4): routine maintenance through the OpenPMS API, one method per business method that the
// Maintenance area routes, with the same results; the mapping between the API's objects and the program's table classes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using DataConnectionBase;
using DbEquipment=OpenPmsDentalBusiness.Equipment;
using DbMaintField=OpenPmsDentalBusiness.MaintField;
using DbMaintItem=OpenPmsDentalBusiness.MaintItem;
using DbMaintRecord=OpenPmsDentalBusiness.MaintRecord;
using DbMaintRecordValue=OpenPmsDentalBusiness.MaintRecordValue;
using DbMaintStep=OpenPmsDentalBusiness.MaintStep;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Routine maintenance through the signed-in user's session (ApiConnection). Each method is what the business method of the same name
	///does in the direct mode, through the API: the business methods call it once ApiRouting.IsRouted(ApiArea.Maintenance) is true. The API writes
	///the security log entries (with the program's texts), so these methods write none. Throws ApiException (412 worded for the item or the
	///completion), and ApplicationException with the direct mode's message where the program checks first (a flagged completion without corrective
	///actions, a correction the user may not make, an item with completions deleted).</summary>
	public static class ApiMaintenance {
		public const int PAGE_SIZE=100;
		///<summary>At most this many pages of one list (100,000 rows): a safety bound, never reached by an office's maintenance.</summary>
		public const int PAGES_MAX=1000;
		///<summary>Above this many completions, their values are read as one list and filtered here instead of one list per completion.</summary>
		public const int RECORDS_READ_ONE_BY_ONE_MAX=20;

		#region Session and helpers
		///<summary>Tests only: the session the calls go through (one to the fake API). Null in the program, which uses ApiConnection's.</summary>
		public static Func<ApiSession>? FuncGetSessionOverride { get; set; }

		private static ApiSession GetSession() {
			return FuncGetSessionOverride!=null ? FuncGetSessionOverride() : ApiConnection.GetSession();
		}

		private static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return GetSession().Send<T>(apiCall);
		}

		///<summary>Something new. saved, isOfClick: KeptCreates.Send.</summary>
		private static ApiResponse<T> SendNew<T>(object saved,ApiCall apiCall,bool isOfClick=false) where T:class {
			return Rows.KeptCreates.Send<T>(GetSession(),saved,apiCall,isOfClick:isOfClick);
		}

		private static Dictionary<string,long> Path(string name,long value) {
			return new Dictionary<string,long> { { name,value } };
		}

		private static string Number(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}

		private static string GetItemResource(long maintItemNum) {
			return ApiOperations.GetMaintItem.GetRelativePath(Path("MaintItemNum",maintItemNum));
		}

		///<summary>Every page of a list, in the API's order. A row seen twice (the list moved between pages) is kept once.</summary>
		private static List<TItem> ReadAll<TList,TItem>(ApiOperation apiOperation,List<KeyValuePair<string,string>> listQuery,Func<TList,List<TItem>> funcItems,
			Func<TList,string?> funcNext,Func<TItem,long?> funcKey) where TList:class
		{
			List<TItem> listItems=new List<TItem>();
			HashSet<long> hashSetKeys=new HashSet<long>();
			int offset=0;
			for(int page=0;page<PAGES_MAX;page++) {
				List<KeyValuePair<string,string>> listQueryPage=new List<KeyValuePair<string,string>>(listQuery) {
					new KeyValuePair<string,string>("Limit",Number(PAGE_SIZE)),
				};
				if(offset>0) {
					listQueryPage.Add(new KeyValuePair<string,string>("Offset",Number(offset)));
				}
				TList list=Send<TList>(new ApiCall(apiOperation) { Query=listQueryPage }).Value!;
				List<TItem> listPage=funcItems(list)??new List<TItem>();
				offset+=listPage.Count;
				foreach(TItem item in listPage) {
					if(hashSetKeys.Add(funcKey(item)??0)) {
						listItems.Add(item);
					}
				}
				if(funcNext(list)==null || listPage.Count==0) {
					return listItems;
				}
			}
			throw new ApiException(apiOperation.OperationId,200,"invalid_answer","","The OpenPMS API's list "+apiOperation.OperationId+" did not end after "
				+PAGES_MAX+" pages.");
		}

		private static List<KeyValuePair<string,string>> Query(params (string name,string? value)[] arrayPairs) {
			return arrayPairs.Where(x => x.value!=null).Select(x => new KeyValuePair<string,string>(x.name,x.value!)).ToList();
		}

		private static string FormatDate(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		///<summary>Null for 404, the object otherwise.</summary>
		private static ApiResponse<T>? SendOrNotFound<T>(ApiCall apiCall) where T:class {
			try {
				return Send<T>(apiCall);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>412 worded for what changed, as the program's other routed windows word it.</summary>
		private static ApiResponse<T> SendIfMatch<T>(ApiCall apiCall,string what) where T:class {
			try {
				return Send<T>(apiCall);
			}
			catch(ApiPreconditionFailedException ex) {
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
			}
		}
		#endregion Session and helpers

		#region Mapping
		///<summary>A date of the API as the schema keeps it: no date is 0001-01-01.</summary>
		public static DateTime FromDate(DateOnly? date) {
			return date==null ? DateTime.MinValue : date.Value.ToDateTime(TimeOnly.MinValue);
		}

		///<summary>A date of the schema for the API: before 1880 (the schema's "no date") is null.</summary>
		public static DateOnly? ToDate(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		///<summary>A practice time of the API (sent with the practice's offset) as the practice's wall clock, as the schema keeps it.</summary>
		public static DateTime FromDateTime(DateTimeOffset? dateTimeOffset) {
			return PracticeClock.FromApi(dateTimeOffset);
		}

		private static long? KeyOrNull(long key) {
			return key==0 ? (long?)null : key;
		}

		///<summary>An enum value by its member's name; a name this build does not know is refused (an answer this program cannot use), the reason
		///logged.</summary>
		public static T ParseEnum<T>(string? name,string field) where T:struct,Enum {
			if(name==null) {
				return default;
			}
			if(Enum.TryParse(name,false,out T value) && Enum.IsDefined(typeof(T),value) && !int.TryParse(name,out _)) {
				return value;
			}
			ApiLog.Write("Maintenance: the OpenPMS API sent an unknown "+field+" ("+ApiTransport.CleanText(name,40)+").");
			throw new ApiException("",200,"invalid_answer","","The OpenPMS API sent a "+field+" this version of the program does not know. Install the "
				+"current release.");
		}

		public static DbMaintItem FromApi(MaintItem maintItem) {
			return new DbMaintItem {
				MaintItemNum=maintItem.MaintItemNum??0,
				ItemName=maintItem.ItemName??"",
				Description=maintItem.Description??"",
				EquipmentNum=maintItem.EquipmentNum??0,
				ScheduleType=ParseEnum<EnumMaintScheduleType>(maintItem.ScheduleType,"schedule type"),
				IntervalCount=maintItem.IntervalCount??0,
				IntervalUnit=ParseEnum<EnumMaintIntervalUnit>(maintItem.IntervalUnit,"interval unit"),
				Weekdays=maintItem.Weekdays??0,
				DateAnchor=FromDate(maintItem.DateAnchor),
				LeadDays=maintItem.LeadDays??0,
				UserNumAssigned=maintItem.UserNumAssigned??0,
				UserGroupNumAssigned=maintItem.UserGroupNumAssigned??0,
				IsHidden=maintItem.IsHidden??false,
				SecUserNumEntry=maintItem.SecUserNumEntry??0,
				SecDateTEntry=FromDateTime(maintItem.SecDateTEntry),
				SecDateTEdit=FromDateTime(maintItem.SecDateTEdit),
			};
		}

		///<summary>A text of several lines as the program's own save stores it (the Crud's StringNote): the windows' boxes end a line with "\n" only, the column has "\r\n".</summary>
		private static string ToText(string? text) {
			return SOut.StringNote(text);
		}

		public static MaintItemCreate ToCreate(DbMaintItem maintItem) {
			return new MaintItemCreate {
				ItemName=maintItem.ItemName??"",
				Description=ToText(maintItem.Description),
				EquipmentNum=KeyOrNull(maintItem.EquipmentNum),
				ScheduleType=maintItem.ScheduleType.ToString(),
				IntervalCount=maintItem.IntervalCount,
				IntervalUnit=maintItem.IntervalUnit.ToString(),
				Weekdays=maintItem.Weekdays,
				DateAnchor=ToDate(maintItem.DateAnchor),
				LeadDays=maintItem.LeadDays,
				UserNumAssigned=KeyOrNull(maintItem.UserNumAssigned),
				UserGroupNumAssigned=KeyOrNull(maintItem.UserGroupNumAssigned),
				IsHidden=maintItem.IsHidden,
			};
		}

		///<summary>The changed settings of an item, and the names of those cleared (sent as null).</summary>
		public static MaintItemUpdate ToUpdate(DbMaintItem maintItem,DbMaintItem maintItemOld,List<string> listNullFields) {
			MaintItemUpdate maintItemUpdate=new MaintItemUpdate();
			if(maintItem.ItemName!=maintItemOld.ItemName) {
				maintItemUpdate.ItemName=maintItem.ItemName??"";
			}
			if(maintItem.Description!=maintItemOld.Description) {
				maintItemUpdate.Description=ToText(maintItem.Description);
			}
			if(maintItem.EquipmentNum!=maintItemOld.EquipmentNum) {
				maintItemUpdate.EquipmentNum=KeyOrNull(maintItem.EquipmentNum);
				if(maintItem.EquipmentNum==0) {
					listNullFields.Add("EquipmentNum");
				}
			}
			if(maintItem.ScheduleType!=maintItemOld.ScheduleType) {
				maintItemUpdate.ScheduleType=maintItem.ScheduleType.ToString();
			}
			if(maintItem.IntervalCount!=maintItemOld.IntervalCount) {
				maintItemUpdate.IntervalCount=maintItem.IntervalCount;
			}
			if(maintItem.IntervalUnit!=maintItemOld.IntervalUnit) {
				maintItemUpdate.IntervalUnit=maintItem.IntervalUnit.ToString();
			}
			if(maintItem.Weekdays!=maintItemOld.Weekdays) {
				maintItemUpdate.Weekdays=maintItem.Weekdays;
			}
			if(maintItem.DateAnchor.Date!=maintItemOld.DateAnchor.Date) {
				maintItemUpdate.DateAnchor=ToDate(maintItem.DateAnchor);
				if(maintItemUpdate.DateAnchor==null) {
					listNullFields.Add("DateAnchor");
				}
			}
			if(maintItem.LeadDays!=maintItemOld.LeadDays) {
				maintItemUpdate.LeadDays=maintItem.LeadDays;
			}
			if(maintItem.UserNumAssigned!=maintItemOld.UserNumAssigned) {
				maintItemUpdate.UserNumAssigned=KeyOrNull(maintItem.UserNumAssigned);
				if(maintItem.UserNumAssigned==0) {
					listNullFields.Add("UserNumAssigned");
				}
			}
			if(maintItem.UserGroupNumAssigned!=maintItemOld.UserGroupNumAssigned) {
				maintItemUpdate.UserGroupNumAssigned=KeyOrNull(maintItem.UserGroupNumAssigned);
				if(maintItem.UserGroupNumAssigned==0) {
					listNullFields.Add("UserGroupNumAssigned");
				}
			}
			if(maintItem.IsHidden!=maintItemOld.IsHidden) {
				maintItemUpdate.IsHidden=maintItem.IsHidden;
			}
			return maintItemUpdate;
		}

		public static DbMaintStep FromApi(MaintStep maintStep) {
			return new DbMaintStep {
				MaintStepNum=maintStep.MaintStepNum??0,
				MaintItemNum=maintStep.MaintItemNum??0,
				ItemOrder=maintStep.ItemOrder??0,
				Description=maintStep.Description??"",
				ImageFileName=maintStep.ImageFileName??"",
			};
		}

		public static DbMaintField FromApi(MaintField maintField) {
			return new DbMaintField {
				MaintFieldNum=maintField.MaintFieldNum??0,
				MaintItemNum=maintField.MaintItemNum??0,
				ItemOrder=maintField.ItemOrder??0,
				FieldName=maintField.FieldName??"",
				FieldType=ParseEnum<EnumMaintFieldType>(maintField.FieldType,"result field type"),
				Unit=maintField.Unit??"",
				HasMin=maintField.HasMin??false,
				ValueMin=(double)(maintField.ValueMin??0),
				HasMax=maintField.HasMax??false,
				ValueMax=(double)(maintField.ValueMax??0),
				IsRequired=maintField.IsRequired??false,
				FailingAnswer=ParseEnum<EnumMaintFailingAnswer>(maintField.FailingAnswer,"failing answer"),
			};
		}

		public static MaintItemSetupStep ToSetup(DbMaintStep maintStep) {
			return new MaintItemSetupStep {
				MaintStepNum=KeyOrNull(maintStep.MaintStepNum),
				Description=maintStep.Description??"",
				ImageFileName=maintStep.ImageFileName??"",
			};
		}

		public static MaintItemSetupField ToSetup(DbMaintField maintField) {
			return new MaintItemSetupField {
				MaintFieldNum=KeyOrNull(maintField.MaintFieldNum),
				FieldName=maintField.FieldName??"",
				FieldType=maintField.FieldType.ToString(),
				Unit=maintField.Unit??"",
				HasMin=maintField.HasMin,
				ValueMin=ToDecimal(maintField.ValueMin),
				HasMax=maintField.HasMax,
				ValueMax=ToDecimal(maintField.ValueMax),
				IsRequired=maintField.IsRequired,
				FailingAnswer=maintField.FailingAnswer.ToString(),
			};
		}

		///<summary>A limit as a decimal; a value no decimal holds (the program's checks never allow one) is refused.</summary>
		private static decimal ToDecimal(double value) {
			if(double.IsNaN(value) || double.IsInfinity(value) || Math.Abs(value)>(double)decimal.MaxValue) {
				throw new ApplicationException("A result field's limit is not a number the OpenPMS API can take.");
			}
			return (decimal)value;
		}

		public static DbMaintRecord FromApi(MaintRecord maintRecord) {
			return new DbMaintRecord {
				MaintRecordNum=maintRecord.MaintRecordNum??0,
				MaintItemNum=maintRecord.MaintItemNum??0,
				DateDone=FromDate(maintRecord.DateDone),
				DateDue=FromDate(maintRecord.DateDue),
				UserNum=maintRecord.UserNum??0,
				Note=maintRecord.Note??"",
				CorrectiveActions=maintRecord.CorrectiveActions??"",
				IsFlagged=maintRecord.IsFlagged??false,
				SecDateTEntry=FromDateTime(maintRecord.SecDateTEntry),
				UserNumCorrected=maintRecord.UserNumCorrected??0,
				DateTCorrected=FromDateTime(maintRecord.DateTCorrected),
			};
		}

		public static DbMaintRecordValue FromApi(MaintRecordValue maintRecordValue) {
			return new DbMaintRecordValue {
				MaintRecordValueNum=maintRecordValue.MaintRecordValueNum??0,
				MaintRecordNum=maintRecordValue.MaintRecordNum??0,
				MaintStepNum=maintRecordValue.MaintStepNum??0,
				MaintFieldNum=maintRecordValue.MaintFieldNum??0,
				ItemOrder=maintRecordValue.ItemOrder??0,
				FieldType=ParseEnum<EnumMaintFieldType>(maintRecordValue.FieldType,"result field type"),
				Label=maintRecordValue.Label??"",
				Unit=maintRecordValue.Unit??"",
				ValueText=maintRecordValue.ValueText??"",
				IsFlagged=maintRecordValue.IsFlagged??false,
			};
		}

		public static MaintRecordValueCreate ToCreate(DbMaintRecordValue maintRecordValue,int itemOrder) {
			return new MaintRecordValueCreate {
				MaintStepNum=KeyOrNull(maintRecordValue.MaintStepNum),
				MaintFieldNum=KeyOrNull(maintRecordValue.MaintFieldNum),
				ItemOrder=itemOrder,
				FieldType=maintRecordValue.FieldType.ToString(),
				Label=maintRecordValue.Label??"",
				Unit=maintRecordValue.Unit??"",
				ValueText=maintRecordValue.ValueText??"",
				IsFlagged=maintRecordValue.IsFlagged,
			};
		}
		#endregion Mapping

		#region Board
		///<summary>READS-SETUP: all that the maintenance board shows, in one call. Of an item's completions there is the last one, and one without a number when an earlier one covers a later day: the board's
		///due dates, status and last completion come out as from all of them. Of the equipment, what the items name.</summary>
		public static (DateTime dateToday,MaintWorkCalendar maintWorkCalendar,List<DbMaintItem> listMaintItems,List<DbMaintRecord> listMaintRecords,List<DbEquipment> listEquipments) GetBoard() {
			MaintBoard maintBoard=Send<MaintBoard>(new ApiCall(ApiOperations.GetMaintBoard)).Value!;
			List<DbMaintRecord> listMaintRecords=maintBoard.Items.SelectMany(x => ToRecords(x.LastRecord,x.DateCoveredThrough)).ToList();
			return (FromDate(maintBoard.DateToday),ToCalendar(maintBoard.WorkDays),maintBoard.Items.Select(x => FromApi(x.Item)).ToList(),listMaintRecords,
				maintBoard.Equipments.Select(x => new DbEquipment { EquipmentNum=x.EquipmentNum??0,Description=x.Description??"",SerialNumber=x.SerialNumber??"" }).ToList());
		}

		///<summary>Of the completions the last one, and one without a number when an earlier one covers a later day: what the due date comes out of.</summary>
		private static List<DbMaintRecord> ToRecords(MaintRecord? maintRecordLast,DateOnly? dateCovered) {
			List<DbMaintRecord> listMaintRecords=new List<DbMaintRecord>();
			if(maintRecordLast==null) {
				return listMaintRecords;
			}
			DbMaintRecord maintRecord=FromApi(maintRecordLast);
			listMaintRecords.Add(maintRecord);
			DateTime dateCoveredThrough=FromDate(dateCovered);
			if(dateCoveredThrough>MaintSchedules.GetCoveredThrough(new List<DbMaintRecord> { maintRecord })) {
				listMaintRecords.Add(new DbMaintRecord { MaintItemNum=maintRecord.MaintItemNum,DateDone=maintRecord.DateDone,DateDue=dateCoveredThrough });
			}
			return listMaintRecords;
		}

		///<summary>MaintItems.GetForWindow (getMaintItemWhole): null when the item is gone. Keeps the item's ETag for its next save: the window shows the item of this answer.</summary>
		public static MaintItemWindowData? GetWindow(long maintItemNum) {
			ApiResponse<MaintItemWhole>? apiResponse=SendOrNotFound<MaintItemWhole>(new ApiCall(ApiOperations.GetMaintItemWhole) { PathValues=Path("MaintItemNum",maintItemNum) });
			if(apiResponse==null) {
				return null;
			}
			MaintItemWhole maintItemWhole=apiResponse.Value!;
			MaintItemWholeItem item=maintItemWhole.Item;
			ApiConnection.ETags.Remember(GetItemResource(maintItemNum),item.ETag);
			return new MaintItemWindowData {
				MaintItem=FromApi(new MaintItem { MaintItemNum=item.MaintItemNum,ItemName=item.ItemName,Description=item.Description,EquipmentNum=item.EquipmentNum,ScheduleType=item.ScheduleType,
					IntervalCount=item.IntervalCount,IntervalUnit=item.IntervalUnit,Weekdays=item.Weekdays,DateAnchor=item.DateAnchor,LeadDays=item.LeadDays,UserNumAssigned=item.UserNumAssigned,
					UserGroupNumAssigned=item.UserGroupNumAssigned,IsHidden=item.IsHidden,SecUserNumEntry=item.SecUserNumEntry,SecDateTEntry=item.SecDateTEntry,SecDateTEdit=item.SecDateTEdit }),
				ListMaintSteps=maintItemWhole.Steps.Select(FromApi).OrderBy(x => x.ItemOrder).ThenBy(x => x.MaintStepNum).ToList(),
				ListMaintFields=maintItemWhole.Fields.Select(FromApi).OrderBy(x => x.ItemOrder).ThenBy(x => x.MaintFieldNum).ToList(),
				ListMaintRecords=ToRecords(maintItemWhole.LastRecord,maintItemWhole.DateCoveredThrough) };
		}
		#endregion Board

		#region Items
		///<summary>MaintItems.GetAll: by name, then number.</summary>
		public static List<DbMaintItem> GetAllItems(bool includeHidden) {
			List<MaintItem> listItems=ReadAll<MaintItemList,MaintItem>(ApiOperations.ListMaintItems,Query(("IsHidden",includeHidden ? null : "false")),
				x => x.Items,x => x.Next,x => x.MaintItemNum);
			return listItems.Select(FromApi).OrderBy(x => x.ItemName,StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.MaintItemNum).ToList();
		}

		///<summary>MaintItems.GetOne: null when not found. Keeps the item's ETag for its next save.</summary>
		public static DbMaintItem? GetOneItem(long maintItemNum) {
			ApiResponse<MaintItem>? apiResponse=SendOrNotFound<MaintItem>(new ApiCall(ApiOperations.GetMaintItem) { PathValues=Path("MaintItemNum",maintItemNum) });
			if(apiResponse==null) {
				return null;
			}
			ApiConnection.ETags.Remember(GetItemResource(maintItemNum),apiResponse.ETag);
			return FromApi(apiResponse.Value!);
		}

		///<summary>The item's ETag as last read in this session, reading the item when this session has not.</summary>
		private static string GetItemETag(long maintItemNum) {
			string eTag=ApiConnection.ETags.Get(GetItemResource(maintItemNum));
			if(eTag!="") {
				return eTag;
			}
			if(GetOneItem(maintItemNum)==null) {
				throw new ApplicationException("This maintenance item was not found. It may have been deleted on another computer.");
			}
			return ApiConnection.ETags.Get(GetItemResource(maintItemNum));
		}

		///<summary>MaintItems.HasRecords.</summary>
		public static bool HasRecords(long maintItemNum) {
			MaintRecordList maintRecordList=Send<MaintRecordList>(new ApiCall(ApiOperations.ListMaintRecords) {
				Query=Query(("MaintItemNum",Number(maintItemNum)),("Limit","1")) }).Value!;
			return maintRecordList.Items.Count>0;
		}

		///<summary>MaintItems.Insert: the new number, also set on the item.</summary>
		public static long InsertItem(DbMaintItem maintItem) {
			ApiResponse<MaintItem> apiResponse=SendNew<MaintItem>(maintItem,new ApiCall(ApiOperations.CreateMaintItem) { Body=ToCreate(maintItem) });
			MaintItem maintItemApi=apiResponse.Value!;
			maintItem.MaintItemNum=maintItemApi.MaintItemNum??0;
			maintItem.SecUserNumEntry=maintItemApi.SecUserNumEntry??0;
			ApiConnection.ETags.Remember(GetItemResource(maintItem.MaintItemNum),apiResponse.ETag);
			return maintItem.MaintItemNum;
		}

		///<summary>MaintItems.Update: true when anything changed (then sent, with the item's ETag).</summary>
		public static bool UpdateItem(DbMaintItem maintItem,DbMaintItem maintItemOld) {
			List<string> listNullFields=new List<string>();
			MaintItemUpdate maintItemUpdate=ToUpdate(maintItem,maintItemOld,listNullFields);
			if(maintItemUpdate.ItemName==null && maintItemUpdate.Description==null && maintItemUpdate.EquipmentNum==null && maintItemUpdate.ScheduleType==null
				&& maintItemUpdate.IntervalCount==null && maintItemUpdate.IntervalUnit==null && maintItemUpdate.Weekdays==null && maintItemUpdate.DateAnchor==null
				&& maintItemUpdate.LeadDays==null && maintItemUpdate.UserNumAssigned==null && maintItemUpdate.UserGroupNumAssigned==null
				&& maintItemUpdate.IsHidden==null && listNullFields.Count==0)
			{
				return false;
			}
			Dictionary<string,long> dictPath=Path("MaintItemNum",maintItem.MaintItemNum);
			ApiResponse<MaintItem> apiResponse=SendIfMatch<MaintItem>(new ApiCall(ApiOperations.UpdateMaintItem) { PathValues=dictPath,Body=maintItemUpdate,
				NullFields=listNullFields,IfMatch=GetItemETag(maintItem.MaintItemNum) },"maintenance item");
			ApiConnection.ETags.Remember(GetItemResource(maintItem.MaintItemNum),apiResponse.ETag);
			return true;
		}

		///<summary>MaintItems.Delete: refused, with the direct mode's message, when the item has a completion (409).</summary>
		public static void DeleteItem(long maintItemNum) {
			string eTag=GetItemETag(maintItemNum);
			try {
				SendIfMatch<ApiEmpty>(new ApiCall(ApiOperations.DeleteMaintItem) { PathValues=Path("MaintItemNum",maintItemNum),IfMatch=eTag },"maintenance item");
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code=="has_completions") {//409 item_busy: another save held the item; its message says so.
				throw new ApplicationException(Lans.g("MaintItems","This item has recorded completions. Hide it instead, so its history is kept."));
			}
			ApiConnection.ETags.Forget(GetItemResource(maintItemNum));
		}

		///<summary>MaintItems.SaveSetup: the item with its whole checklist and field list in one request (createMaintItemSetup, or saveMaintItemSetup
		///with the item's ETag). The API writes the audit entries; isStepsChanged, isFieldsChanged and the texts are the direct mode's. Sets the new
		///numbers on the item, steps and fields. Returns the item's MaintItemNum.</summary>
		public static long SaveSetup(DbMaintItem maintItem,DbMaintItem? maintItemOld,List<DbMaintStep> listMaintSteps,List<DbMaintField> listMaintFields) {
			MaintItemSetupRequest maintItemSetupRequest=new MaintItemSetupRequest {
				Item=ToCreate(maintItem),
				Steps=listMaintSteps.Select(ToSetup).ToList(),
				Fields=listMaintFields.Select(ToSetup).ToList(),
			};
			ApiResponse<MaintItemSetup> apiResponse;
			if(maintItemOld==null) {
				apiResponse=SendNew<MaintItemSetup>(maintItem,new ApiCall(ApiOperations.CreateMaintItemSetup) { Body=maintItemSetupRequest });
			}
			else {
				apiResponse=SendIfMatch<MaintItemSetup>(new ApiCall(ApiOperations.SaveMaintItemSetup) { PathValues=Path("MaintItemNum",maintItem.MaintItemNum),
					Body=maintItemSetupRequest,IfMatch=GetItemETag(maintItem.MaintItemNum) },"maintenance item");
			}
			MaintItemSetup maintItemSetup=apiResponse.Value!;
			maintItem.MaintItemNum=maintItemSetup.Item.MaintItemNum??0;
			for(int i=0;i<listMaintSteps.Count && i<maintItemSetup.Steps.Count;i++) {
				listMaintSteps[i].MaintStepNum=maintItemSetup.Steps[i].MaintStepNum??0;
				listMaintSteps[i].MaintItemNum=maintItem.MaintItemNum;
				listMaintSteps[i].ItemOrder=i;
			}
			for(int i=0;i<listMaintFields.Count && i<maintItemSetup.Fields.Count;i++) {
				listMaintFields[i].MaintFieldNum=maintItemSetup.Fields[i].MaintFieldNum??0;
				listMaintFields[i].MaintItemNum=maintItem.MaintItemNum;
				listMaintFields[i].ItemOrder=i;
			}
			ApiConnection.ETags.Remember(GetItemResource(maintItem.MaintItemNum),apiResponse.ETag);
			return maintItem.MaintItemNum;
		}
		#endregion Items

		#region Steps and fields
		///<summary>MaintSteps.GetForItem: in order.</summary>
		public static List<DbMaintStep> GetSteps(long maintItemNum) {
			return ReadAll<MaintStepList,MaintStep>(ApiOperations.ListMaintSteps,Query(("MaintItemNum",Number(maintItemNum))),x => x.Items,x => x.Next,
				x => x.MaintStepNum).Select(FromApi).OrderBy(x => x.ItemOrder).ThenBy(x => x.MaintStepNum).ToList();
		}

		///<summary>MaintFields.GetForItem: in order.</summary>
		public static List<DbMaintField> GetFields(long maintItemNum) {
			return ReadAll<MaintFieldList,MaintField>(ApiOperations.ListMaintFields,Query(("MaintItemNum",Number(maintItemNum))),x => x.Items,x => x.Next,
				x => x.MaintFieldNum).Select(FromApi).OrderBy(x => x.ItemOrder).ThenBy(x => x.MaintFieldNum).ToList();
		}

		///<summary>MaintSteps.Sync: the item saved with this checklist and its current fields, in one request.</summary>
		public static void SyncSteps(long maintItemNum,List<DbMaintStep> listMaintSteps) {
			DbMaintItem maintItem=GetOneItem(maintItemNum)??throw new ApplicationException("This maintenance item was not found.");
			SaveSetup(maintItem,maintItem.Copy(),listMaintSteps,GetFields(maintItemNum));
		}

		///<summary>MaintFields.Sync: the item saved with these fields and its current checklist, in one request.</summary>
		public static void SyncFields(long maintItemNum,List<DbMaintField> listMaintFields) {
			DbMaintItem maintItem=GetOneItem(maintItemNum)??throw new ApplicationException("This maintenance item was not found.");
			SaveSetup(maintItem,maintItem.Copy(),GetSteps(maintItemNum),listMaintFields);
		}
		#endregion Steps and fields

		#region Completions
		private static List<DbMaintRecord> Newest(IEnumerable<DbMaintRecord> records) {
			return records.OrderByDescending(x => x.DateDone).ThenByDescending(x => x.MaintRecordNum).ToList();
		}

		private static List<DbMaintRecord> ListRecords(List<KeyValuePair<string,string>> listQuery) {
			return ReadAll<MaintRecordList,MaintRecord>(ApiOperations.ListMaintRecords,listQuery,x => x.Items,x => x.Next,x => x.MaintRecordNum)
				.Select(FromApi).ToList();
		}

		///<summary>MaintRecords.GetForItems: every completion of the items (all items for null), newest first.</summary>
		public static List<DbMaintRecord> GetRecordsForItems(List<long>? listMaintItemNums) {
			if(listMaintItemNums==null) {
				return Newest(ListRecords(Query()));
			}
			List<DbMaintRecord> listRecords=new List<DbMaintRecord>();
			foreach(long maintItemNum in listMaintItemNums.Distinct()) {
				listRecords.AddRange(ListRecords(Query(("MaintItemNum",Number(maintItemNum)))));
			}
			return Newest(listRecords);
		}

		///<summary>MaintRecords.GetForDateRange: done from dateFrom to dateTo, of one item or all (0), newest first.</summary>
		public static List<DbMaintRecord> GetRecordsForDateRange(DateTime dateFrom,DateTime dateTo,long maintItemNum) {
			return Newest(ListRecords(Query(("DateFrom",FormatDate(dateFrom)),("DateTo",FormatDate(dateTo)),
				("MaintItemNum",maintItemNum==0 ? null : Number(maintItemNum)))));
		}

		///<summary>MaintRecords.GetOne: null when not found.</summary>
		public static DbMaintRecord? GetOneRecord(long maintRecordNum) {
			ApiResponse<MaintRecord>? apiResponse=SendOrNotFound<MaintRecord>(new ApiCall(ApiOperations.GetMaintRecord) {
				PathValues=Path("MaintRecordNum",maintRecordNum) });
			return apiResponse==null ? null : FromApi(apiResponse.Value!);
		}

		///<summary>MaintRecords.Insert: the direct mode's checks first (its message), then createMaintRecord; the API sets the user, the flag and the
		///time and writes the audit entry. Sets the results on the completion and its values. Returns the new MaintRecordNum.</summary>
		public static long InsertRecord(DbMaintRecord maintRecord,List<DbMaintRecordValue> listMaintRecordValues) {
			bool isFlagged=listMaintRecordValues.Any(x => x.IsFlagged);
			string? errorCorrective=MaintValues.GetCorrectiveActionsError(isFlagged,maintRecord.CorrectiveActions);
			if(errorCorrective!=null) {
				throw new ApplicationException(errorCorrective);
			}
			MaintRecordCreateRequest maintRecordCreateRequest=new MaintRecordCreateRequest {
				MaintItemNum=maintRecord.MaintItemNum,
				DateDone=ToDate(maintRecord.DateDone),
				DateDue=ToDate(maintRecord.DateDue),
				Note=ToText(maintRecord.Note),
				CorrectiveActions=ToText(MaintValues.GetCorrectiveActionsToSave(isFlagged,maintRecord.CorrectiveActions)),
				Values=listMaintRecordValues.Select((x,i) => ToCreate(x,i)).ToList(),
			};
			MaintRecord maintRecordApi=SendNew<MaintRecord>(maintRecord,new ApiCall(ApiOperations.CreateMaintRecord) { Body=maintRecordCreateRequest },isOfClick:true).Value!;
			DbMaintRecord maintRecordSaved=FromApi(maintRecordApi);
			maintRecord.MaintRecordNum=maintRecordSaved.MaintRecordNum;
			maintRecord.UserNum=maintRecordSaved.UserNum;
			maintRecord.IsFlagged=maintRecordSaved.IsFlagged;
			maintRecord.CorrectiveActions=maintRecordSaved.CorrectiveActions;
			maintRecord.SecDateTEntry=maintRecordSaved.SecDateTEntry;
			for(int i=0;i<listMaintRecordValues.Count;i++) {
				listMaintRecordValues[i].MaintRecordNum=maintRecord.MaintRecordNum;
				listMaintRecordValues[i].ItemOrder=i;
			}
			return maintRecord.MaintRecordNum;
		}

		///<summary>MaintRecords.Correct: the same plan as the direct mode (MaintCorrections.GetPlan) from the API's completion, lines and the item's
		///current fields; "" when nothing changes (nothing sent). Else correctMaintRecord with every line of the completion, corrected, which writes
		///the audit entry; returns the entry's text as the direct mode does. The direct mode's messages for a completion not found or a user who may
		///not correct it (the API checks both too).</summary>
		public static string CorrectRecord(long maintRecordNum,string note,List<DbMaintRecordValue> listMaintRecordValues,string? correctiveActions,
			Userod? userod,bool hasMaintenanceSetup)
		{
			DbMaintRecord maintRecordOld=GetOneRecord(maintRecordNum)
				??throw new ApplicationException(Lans.g("MaintRecords","This completion was not found. It may have been removed from the database."));
			if(userod==null || !MaintCorrections.CanCorrect(userod,maintRecordOld,hasMaintenanceSetup)) {
				throw new ApplicationException(Lans.g("MaintRecords","Only the user who recorded this completion or a user with Maintenance Setup can correct it."));
			}
			List<DbMaintRecordValue> listValuesOld=GetValuesForRecord(maintRecordNum);
			List<DbMaintField> listMaintFields=GetFields(maintRecordOld.MaintItemNum);
			MaintCorrections.CorrectionPlan correctionPlan=MaintCorrections.GetPlan(maintRecordOld,listValuesOld,note,
				correctiveActions??maintRecordOld.CorrectiveActions,listMaintRecordValues,listMaintFields);
			if(correctionPlan.Error!=null) {
				throw new ApplicationException(correctionPlan.Error);
			}
			if(!correctionPlan.IsChanging) {
				return "";
			}
			Dictionary<long,DbMaintRecordValue> dictChanged=correctionPlan.ListValuesChanged.ToDictionary(x => x.MaintRecordValueNum);
			List<MaintRecordValueCreate> listValues=listValuesOld
				.Select((x,i) => ToCreate(dictChanged.TryGetValue(x.MaintRecordValueNum,out DbMaintRecordValue? changed) ? changed : x,i)).ToList();
			Send<MaintRecord>(new ApiCall(ApiOperations.CorrectMaintRecord) {
				PathValues=Path("MaintRecordNum",maintRecordNum),
				Body=new CorrectMaintRecordRequest { Note=ToText(correctionPlan.MaintRecord.Note),CorrectiveActions=correctiveActions==null ? null : ToText(correctiveActions),Values=listValues },
			});
			DbMaintItem? maintItem=GetOneItem(maintRecordOld.MaintItemNum);
			return MaintAudit.GetTextCorrected(maintItem?.ItemName??"",maintRecordOld,correctionPlan);
		}

		///<summary>MaintRecordValues.GetForRecord: in order.</summary>
		public static List<DbMaintRecordValue> GetValuesForRecord(long maintRecordNum) {
			return ListValues(Query(("MaintRecordNum",Number(maintRecordNum)))).OrderBy(x => x.ItemOrder).ThenBy(x => x.MaintRecordValueNum).ToList();
		}

		private static List<DbMaintRecordValue> ListValues(List<KeyValuePair<string,string>> listQuery) {
			return ReadAll<MaintRecordValueList,MaintRecordValue>(ApiOperations.ListMaintRecordValues,listQuery,x => x.Items,x => x.Next,
				x => x.MaintRecordValueNum).Select(FromApi).ToList();
		}

		///<summary>MaintRecordValues.GetForRecords: by completion, then in order. One list per completion for a few, else every value once.</summary>
		public static List<DbMaintRecordValue> GetValuesForRecords(List<long> listMaintRecordNums) {
			HashSet<long> hashSetNums=new HashSet<long>(listMaintRecordNums);
			if(hashSetNums.Count==0) {
				return new List<DbMaintRecordValue>();
			}
			List<DbMaintRecordValue> listValues;
			if(hashSetNums.Count<=RECORDS_READ_ONE_BY_ONE_MAX) {
				listValues=hashSetNums.SelectMany(x => ListValues(Query(("MaintRecordNum",Number(x))))).ToList();
			}
			else {
				listValues=ListValues(Query()).Where(x => hashSetNums.Contains(x.MaintRecordNum)).ToList();
			}
			return listValues.OrderBy(x => x.MaintRecordNum).ThenBy(x => x.ItemOrder).ThenBy(x => x.MaintRecordValueNum).ToList();
		}
		#endregion Completions

		#region Work days
		///<summary>API-SET-1: the work days' key in the settings catalog (part Maintenance), written as weekday names.</summary>
		public const string KeyWorkDays="Maintenance.WorkDays";

		///<summary>MaintWorkDays.GetWeekdays: the setting, from the settings catalog's values (part Maintenance), its ETag kept for the next save.</summary>
		public static int GetWeekdays() {
			ApiSettingsSection apiSettingsSection=new ApiSettingsClient(GetSession,ApiConnection.ETags).GetValues(ApiSettingsParts.Maintenance);
			apiSettingsSection.Values.TryGetPropertyValue(KeyWorkDays,out JsonNode? jsonNode);
			return MaintWorkCalendar.ParseWeekdays(ToWeekdays(jsonNode).ToString(CultureInfo.InvariantCulture));
		}

		///<summary>MaintWorkDays.SaveWeekdays: with the values' ETag (read first when this session has not); the API writes the audit entry and
		///signals the workstations. A 412 says the work days changed on another computer.</summary>
		public static void SaveWeekdays(int weekdays) {
			string resource=ApiSettingsClient.GetValuesResource(ApiSettingsParts.Maintenance);
			string eTag=ApiConnection.ETags.Get(resource);
			if(eTag=="") {
				GetWeekdays();
				eTag=ApiConnection.ETags.Get(resource);
			}
			JsonObject jsonObjectChanges=new JsonObject { [KeyWorkDays]=ToWeekdayNames(weekdays) };
			try {
				new ApiSettingsClient(GetSession,ApiConnection.ETags).SaveValues(ApiSettingsParts.Maintenance,jsonObjectChanges,eTag,new List<SystemSetting>());
			}
			catch(ApiPreconditionFailedException ex) {
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,"work days setting");
			}
		}

		///<summary>The weekday names (Sunday first) as the maintenance bit mask (Sunday 1 ... Saturday 64); 0 for none or a value that is not a list.</summary>
		public static int ToWeekdays(JsonNode? jsonNode) {
			int weekdays=0;
			if(!(jsonNode is JsonArray jsonArray)) {
				return 0;
			}
			foreach(JsonNode? jsonNodeDay in jsonArray) {
				if(jsonNodeDay is JsonValue jsonValue && jsonValue.TryGetValue(out string? day)) {
					int index=ApiSettingsEditor.WeekdayNames.ToList().IndexOf(day??"");
					if(index>=0) {
						weekdays|=1<<index;
					}
				}
			}
			return weekdays;
		}

		///<summary>The bit mask as the catalog's weekday names, in the week's order.</summary>
		public static JsonArray ToWeekdayNames(int weekdays) {
			JsonArray jsonArray=new JsonArray();
			for(int i=0;i<ApiSettingsEditor.WeekdayNames.Count;i++) {
				if((weekdays & (1<<i))!=0) {
					jsonArray.Add(ApiSettingsEditor.WeekdayNames[i]);
				}
			}
			return jsonArray;
		}

		///<summary>MaintWorkDays.GetCalendar: the same calendar, from getMaintWorkDays.</summary>
		public static MaintWorkCalendar GetCalendar(DateTime dateFrom,DateTime dateTo) {
			MaintWorkDays maintWorkDays=Send<MaintWorkDays>(new ApiCall(ApiOperations.GetMaintWorkDays) {
				Query=Query(("DateFrom",FormatDate(dateFrom)),("DateTo",FormatDate(dateTo))) }).Value!;
			return ToCalendar(maintWorkDays);
		}

		private static MaintWorkCalendar ToCalendar(MaintWorkDays maintWorkDays) {
			return new MaintWorkCalendar(maintWorkDays.ScheduledDays.Select(x => x.ToDateTime(TimeOnly.MinValue)),
				maintWorkDays.Holidays.Select(x => x.ToDateTime(TimeOnly.MinValue)),
				MaintWorkCalendar.ParseWeekdays(maintWorkDays.Weekdays.ToString(CultureInfo.InvariantCulture)));
		}
		#endregion Work days
	}
}
