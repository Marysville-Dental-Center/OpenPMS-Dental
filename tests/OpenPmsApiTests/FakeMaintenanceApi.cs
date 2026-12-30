// MAINT-API-1: the Equipment Maintenance part of the fake OpenPMS API (docs/specs/maintenance-api.md): items (ETag, If-Match, 412, 409 when an
// item with completions is deleted), the one-request setup, steps and fields, completions (422 corrective_actions_required) and their correction,
// values, the work days and their setting, paged by Offset and Limit. It writes the audit entries with the program's texts, as the API must.
// In memory, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using DbMaintField=OpenPmsDentalBusiness.MaintField;
using DbMaintItem=OpenPmsDentalBusiness.MaintItem;
using DbMaintRecord=OpenPmsDentalBusiness.MaintRecord;
using DbMaintRecordValue=OpenPmsDentalBusiness.MaintRecordValue;
using DbMaintStep=OpenPmsDentalBusiness.MaintStep;

namespace OpenPmsApi.Tests {
	public sealed class FakeMaintenanceApi {
		private readonly object _lock=new object();
		private long _numLast;
		public Dictionary<long,DbMaintItem> DictItems { get; }=new Dictionary<long,DbMaintItem>();
		public Dictionary<long,int> DictItemVersions { get; }=new Dictionary<long,int>();
		public List<DbMaintStep> ListSteps { get; }=new List<DbMaintStep>();
		public List<DbMaintField> ListFields { get; }=new List<DbMaintField>();
		public List<DbMaintRecord> ListRecords { get; }=new List<DbMaintRecord>();
		public List<DbMaintRecordValue> ListValues { get; }=new List<DbMaintRecordValue>();
		public List<DateOnly> ListScheduledDays { get; }=new List<DateOnly>();
		public List<DateOnly> ListHolidays { get; }=new List<DateOnly>();
		public int Weekdays { get; set; }=62;
		public int WeekdaysVersion { get; set; }=1;

		///<summary>API-SET-1: the work days saved through the settings catalog (FakeSettingsApi, bound by FakeApiServer): the API's audit entry and
		///a new version.</summary>
		public void SaveWeekdaysFromSettings(int weekdays) {
			lock(_lock) {
				ListAudit.Add(("MaintenanceSetup",0,OpenPmsDentalBusiness.MaintAudit.GetTextWorkDaysChanged(Weekdays,weekdays)));
				Weekdays=weekdays;
				WeekdaysVersion++;
			}
		}
		///<summary>The security log the API writes: (permission, FKey, text).</summary>
		public List<(string perm,long fKey,string text)> ListAudit { get; }=new List<(string,long,string)>();
		///<summary>Every request: "METHOD path?query".</summary>
		public List<string> ListRequests { get; }=new List<string>();
		///<summary>Every body the program sent, by "METHOD path".</summary>
		public List<Tuple<string,string>> ListBodies { get; }=new List<Tuple<string,string>>();
		///<summary>The user the fake records completions for.</summary>
		public long UserNum { get; set; }=7;

		public DateOnly DateToday { get; set; }=new DateOnly(2026,12,4);

		public static SystemPart MakePart(params string[] arrayExcept) {
			SystemPart systemPart=new SystemPart { Name="maintenance",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/maintitems",Since="1.0",
				Operations=ApiRouting.GetOperationIds(ApiArea.Maintenance).Except(arrayExcept).ToList() });
			return systemPart;
		}

		public long NextNum() {
			lock(_lock) {
				return ++_numLast;
			}
		}

		///<summary>Moves an item's version, as a save on another computer does.</summary>
		public void ChangeElsewhere(long maintItemNum) {
			lock(_lock) {
				DictItemVersions[maintItemNum]++;
			}
		}

		private static string ETag(int version) {
			return "\"v"+version.ToString(CultureInfo.InvariantCulture)+"\"";
		}

		#region Answer
		public FakeAnswer Answer(string method,string path,string query,string body,string ifMatch) {
			Dictionary<string,string> dictQuery=ParseQuery(query);
			string[] arrayParts=path.Trim('/').Split('/');//maintitems, 4, Setup
			string resource=arrayParts[0];
			long num=arrayParts.Length>1 && long.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out long value) ? value : 0;
			string action=arrayParts.Length>1 && num==0 ? arrayParts[1] : (arrayParts.Length>2 ? arrayParts[2] : "");
			lock(_lock) {
				ListRequests.Add(method+" "+path+query);
				if(body!="") {
					ListBodies.Add(Tuple.Create(method+" "+path,body));
				}
				switch(resource) {
					case "maintitems":
						return AnswerItems(method,num,action,body,ifMatch,dictQuery);
					case "maintsteps":
						return Page(ListSteps.Where(x => !dictQuery.ContainsKey("MaintItemNum") || x.MaintItemNum==GetLong(dictQuery,"MaintItemNum"))
							.Select(ToApi).Cast<object>().ToList(),dictQuery);
					case "maintfields":
						return Page(ListFields.Where(x => !dictQuery.ContainsKey("MaintItemNum") || x.MaintItemNum==GetLong(dictQuery,"MaintItemNum"))
							.Select(ToApi).Cast<object>().ToList(),dictQuery);
					case "maintrecords":
						return AnswerRecords(method,num,action,body,dictQuery);
					case "maintrecordvalues":
						return Page(ListValues.Where(x => !dictQuery.ContainsKey("MaintRecordNum") || x.MaintRecordNum==GetLong(dictQuery,"MaintRecordNum"))
							.Select(ToApi).Cast<object>().ToList(),dictQuery);
				}
			}
			return Problem(404,"not_found","No such maintenance path.");
		}

		private FakeAnswer AnswerItems(string method,long num,string action,string body,string ifMatch,Dictionary<string,string> dictQuery) {
			if(action=="WorkDays") {
				DateOnly dateFrom=DateOnly.ParseExact(dictQuery["DateFrom"],"yyyy-MM-dd",CultureInfo.InvariantCulture);
				DateOnly dateTo=DateOnly.ParseExact(dictQuery["DateTo"],"yyyy-MM-dd",CultureInfo.InvariantCulture);
				if(dateTo<dateFrom || dateTo.DayNumber-dateFrom.DayNumber>1200) {
					return Problem(400,"bad_request","The range is longer than 1200 days.");
				}
				return Json(200,new MaintWorkDays { DateFrom=dateFrom,DateTo=dateTo,Weekdays=Weekdays,
					ScheduledDays=ListScheduledDays.Where(x => x>=dateFrom && x<=dateTo).OrderBy(x => x).ToList(),
					Holidays=ListHolidays.Where(x => x>=dateFrom && x<=dateTo).OrderBy(x => x).ToList() },"");
			}
			if(action=="Board") {
				MaintBoard maintBoard=new MaintBoard { DateToday=DateToday,Equipments=new List<ApiEquipment> { new ApiEquipment { EquipmentNum=5,Description="Sample sterilizer",SerialNumber="S1" } },
					WorkDays=new MaintWorkDays { DateFrom=DateToday.AddDays(-400),DateTo=DateToday.AddDays(800),Weekdays=Weekdays,ScheduledDays=ListScheduledDays,Holidays=ListHolidays },
					Items=DictItems.Values.Select(x => {
						List<DbMaintRecord> listRecordsItem=ListRecords.Where(y => y.MaintItemNum==x.MaintItemNum).OrderByDescending(y => y.DateDone).ThenByDescending(y => y.MaintRecordNum).ToList();
						return new MaintBoardItem { Item=ToApi(x),LastRecord=listRecordsItem.Count==0 ? null : ToApi(listRecordsItem[0]),
							DateLastDone=listRecordsItem.Count==0 ? (DateOnly?)null : DateOnly.FromDateTime(listRecordsItem[0].DateDone),
							DateCoveredThrough=listRecordsItem.Count==0 ? (DateOnly?)null : DateOnly.FromDateTime(listRecordsItem.Max(y => y.DateDue>y.DateDone ? y.DateDue : y.DateDone)) };
					}).ToList() };
				//an item that was never done has its three values as null, not left out
				return new FakeAnswer { Status=200,ETag="",Body=JsonSerializer.Serialize(maintBoard,new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never }) };
			}
			if(action=="Setup") {
				return AnswerSetup(num,body,ifMatch);
			}
			if(num==0) {
				if(method=="GET") {
					bool? isHidden=dictQuery.TryGetValue("IsHidden",out string? hidden) ? hidden=="true" : (bool?)null;
					return Page(DictItems.Values.Where(x => isHidden==null || x.IsHidden==isHidden).OrderBy(x => x.MaintItemNum).Select(ToApi).Cast<object>().ToList(),
						dictQuery);
				}
				MaintItemCreate maintItemCreate=JsonSerializer.Deserialize<MaintItemCreate>(body,ApiJson.Options)!;
				DbMaintItem maintItem=FromCreate(maintItemCreate,NextNum());
				maintItem.SecUserNumEntry=UserNum;
				DictItems[maintItem.MaintItemNum]=maintItem;
				DictItemVersions[maintItem.MaintItemNum]=1;
				return Json(201,ToApi(maintItem),ETag(1));
			}
			if(!DictItems.TryGetValue(num,out DbMaintItem? maintItemStored)) {
				return Problem(404,"not_found","No such item.");
			}
			if(action=="Whole") {
				List<DbMaintRecord> listRecordsItem=ListRecords.Where(y => y.MaintItemNum==num).OrderByDescending(y => y.DateDone).ThenByDescending(y => y.MaintRecordNum).ToList();
				MaintItemWholeItem maintItemWholeItem=JsonSerializer.Deserialize<MaintItemWholeItem>(new JsonObject(JsonSerializer.SerializeToNode(ToApi(maintItemStored),ApiJson.Options)!.AsObject()
					.Select(x => KeyValuePair.Create(x.Key,x.Value?.DeepClone())).Append(KeyValuePair.Create("ETag",(JsonNode?)ETag(DictItemVersions[num])))).ToJsonString(),ApiJson.Options)!;
				return new FakeAnswer { Status=200,ETag="",Body=JsonSerializer.Serialize(new MaintItemWhole { Item=maintItemWholeItem,Steps=ListSteps.Where(x => x.MaintItemNum==num).Select(ToApi).ToList(),
					Fields=ListFields.Where(x => x.MaintItemNum==num).Select(ToApi).ToList(),LastRecord=listRecordsItem.Count==0 ? null : ToApi(listRecordsItem[0]),
					DateLastDone=listRecordsItem.Count==0 ? (DateOnly?)null : DateOnly.FromDateTime(listRecordsItem[0].DateDone),
					DateCoveredThrough=listRecordsItem.Count==0 ? (DateOnly?)null : DateOnly.FromDateTime(listRecordsItem.Max(y => y.DateDue>y.DateDone ? y.DateDue : y.DateDone)) },
					new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never }) };
			}
			switch(method) {
				case "GET":
					return Json(200,ToApi(maintItemStored),ETag(DictItemVersions[num]));
				case "PUT":
					if(ifMatch!=ETag(DictItemVersions[num])) {
						return Problem(412,"precondition_failed","The item changed.");
					}
					ApplyUpdate(maintItemStored,JsonNode.Parse(body)!.AsObject());
					DictItemVersions[num]++;
					return Json(200,ToApi(maintItemStored),ETag(DictItemVersions[num]));
				case "DELETE":
					if(ifMatch!=ETag(DictItemVersions[num])) {
						return Problem(412,"precondition_failed","The item changed.");
					}
					if(ListRecords.Any(x => x.MaintItemNum==num)) {
						return Problem(409,"has_completions","The item has recorded completions.");
					}
					DictItems.Remove(num);
					ListSteps.RemoveAll(x => x.MaintItemNum==num);
					ListFields.RemoveAll(x => x.MaintItemNum==num);
					ListAudit.Add(("MaintenanceSetup",num,OpenPmsDentalBusiness.MaintAudit.GetTextDeleted(maintItemStored)));
					return new FakeAnswer { Status=204 };
			}
			return Problem(405,"method_not_allowed","No.");
		}

		private FakeAnswer AnswerSetup(long num,string body,string ifMatch) {
			MaintItemSetupRequest maintItemSetupRequest=JsonSerializer.Deserialize<MaintItemSetupRequest>(body,ApiJson.Options)!;
			DbMaintItem? maintItemOld=null;
			if(num!=0) {
				if(!DictItems.TryGetValue(num,out maintItemOld)) {
					return Problem(404,"not_found","No such item.");
				}
				if(ifMatch!=ETag(DictItemVersions[num])) {
					return Problem(412,"precondition_failed","The item changed.");
				}
			}
			foreach(MaintItemSetupStep maintItemSetupStep in maintItemSetupRequest.Steps) {
				string imageFileName=maintItemSetupStep.ImageFileName??"";
				if(imageFileName!="" && !OpenPmsDentalBusiness.MaintAttachments.IsPictureFileNameSafe(imageFileName)) {
					return Problem(422,"validation_failed","A step picture's name is not valid.");
				}
			}
			long maintItemNum=num!=0 ? num : NextNum();
			DbMaintItem maintItem=FromCreate(maintItemSetupRequest.Item,maintItemNum);
			maintItem.SecUserNumEntry=maintItemOld?.SecUserNumEntry??UserNum;
			List<DbMaintStep> listStepsOld=ListSteps.Where(x => x.MaintItemNum==maintItemNum).OrderBy(x => x.ItemOrder).ToList();
			List<DbMaintField> listFieldsOld=ListFields.Where(x => x.MaintItemNum==maintItemNum).OrderBy(x => x.ItemOrder).ToList();
			List<DbMaintStep> listSteps=maintItemSetupRequest.Steps.Select((x,i) => new DbMaintStep { MaintStepNum=x.MaintStepNum??NextNum(),MaintItemNum=maintItemNum,
				ItemOrder=i,Description=x.Description,ImageFileName=x.ImageFileName??"" }).ToList();
			List<DbMaintField> listFields=maintItemSetupRequest.Fields.Select((x,i) => new DbMaintField { MaintFieldNum=x.MaintFieldNum??NextNum(),
				MaintItemNum=maintItemNum,ItemOrder=i,FieldName=x.FieldName,FieldType=ApiMaintenance.ParseEnum<OpenPmsDentalBusiness.EnumMaintFieldType>(x.FieldType,"type"),
				Unit=x.Unit??"",HasMin=x.HasMin??false,ValueMin=(double)(x.ValueMin??0),HasMax=x.HasMax??false,ValueMax=(double)(x.ValueMax??0),
				IsRequired=x.IsRequired??false,
				FailingAnswer=ApiMaintenance.ParseEnum<OpenPmsDentalBusiness.EnumMaintFailingAnswer>(x.FailingAnswer,"failing answer") }).ToList();
			//The audit entries in the program's words: the same plan as the direct mode.
			List<DbMaintStep> listStepsCompare=maintItemSetupRequest.Steps.Select((x,i) => new DbMaintStep { MaintStepNum=x.MaintStepNum??0,
				Description=x.Description,ImageFileName=x.ImageFileName??"" }).ToList();
			List<DbMaintField> listFieldsCompare=listFields.Select((x,i) => { DbMaintField maintField=x.Copy(); maintField.MaintFieldNum=maintItemSetupRequest.Fields[i].MaintFieldNum??0;
				return maintField; }).ToList();
			OpenPmsDentalBusiness.MaintSetupPlan maintSetupPlan=OpenPmsDentalBusiness.MaintSetup.GetPlan(maintItem,maintItemOld,listStepsCompare,listStepsOld,
				listFieldsCompare,listFieldsOld);
			foreach(string logText in maintSetupPlan.ListLogTexts) {
				ListAudit.Add(("MaintenanceSetup",maintItemNum,logText));
			}
			DictItems[maintItemNum]=maintItem;
			DictItemVersions[maintItemNum]=DictItemVersions.TryGetValue(maintItemNum,out int version) ? version+1 : 1;
			ListSteps.RemoveAll(x => x.MaintItemNum==maintItemNum);
			ListSteps.AddRange(listSteps);
			ListFields.RemoveAll(x => x.MaintItemNum==maintItemNum);
			ListFields.AddRange(listFields);
			MaintItemSetup maintItemSetup=new MaintItemSetup { Item=ToApi(maintItem),Steps=listSteps.Select(ToApi).ToList(),Fields=listFields.Select(ToApi).ToList() };
			return Json(200,maintItemSetup,ETag(DictItemVersions[maintItemNum]));
		}

		private FakeAnswer AnswerRecords(string method,long num,string action,string body,Dictionary<string,string> dictQuery) {
			if(num==0 && method=="GET") {
				IEnumerable<DbMaintRecord> records=ListRecords;
				if(dictQuery.ContainsKey("MaintItemNum")) {
					records=records.Where(x => x.MaintItemNum==GetLong(dictQuery,"MaintItemNum"));
				}
				if(dictQuery.TryGetValue("DateFrom",out string? dateFrom)) {
					records=records.Where(x => x.DateDone>=DateTime.ParseExact(dateFrom,"yyyy-MM-dd",CultureInfo.InvariantCulture));
				}
				if(dictQuery.TryGetValue("DateTo",out string? dateTo)) {
					records=records.Where(x => x.DateDone<=DateTime.ParseExact(dateTo,"yyyy-MM-dd",CultureInfo.InvariantCulture));
				}
				return Page(records.OrderBy(x => x.MaintRecordNum).Select(ToApi).Cast<object>().ToList(),dictQuery);
			}
			if(num==0 && method=="POST") {
				MaintRecordCreateRequest maintRecordCreateRequest=JsonSerializer.Deserialize<MaintRecordCreateRequest>(body,ApiJson.Options)!;
				bool isFlagged=maintRecordCreateRequest.Values.Any(x => x.IsFlagged==true);
				if(isFlagged && string.IsNullOrWhiteSpace(maintRecordCreateRequest.CorrectiveActions)) {
					return Problem(422,"corrective_actions_required","A flagged completion needs corrective actions.");
				}
				DbMaintRecord maintRecord=new DbMaintRecord { MaintRecordNum=NextNum(),MaintItemNum=maintRecordCreateRequest.MaintItemNum??0,
					DateDone=ApiMaintenance.FromDate(maintRecordCreateRequest.DateDone),DateDue=ApiMaintenance.FromDate(maintRecordCreateRequest.DateDue),UserNum=UserNum,
					Note=maintRecordCreateRequest.Note??"",CorrectiveActions=isFlagged ? maintRecordCreateRequest.CorrectiveActions??"" : "",IsFlagged=isFlagged,
					SecDateTEntry=new DateTime(2026,12,4,9,30,0) };
				ListRecords.Add(maintRecord);
				ListValues.AddRange(maintRecordCreateRequest.Values.Select((x,i) => FromCreate(x,maintRecord.MaintRecordNum,i)));
				DbMaintItem maintItem=DictItems[maintRecord.MaintItemNum];
				ListAudit.Add(("MaintenanceRecord",maintItem.MaintItemNum,OpenPmsDentalBusiness.MaintAudit.GetTextRecorded(maintItem,maintRecord)));
				return Json(201,ToApi(maintRecord),ETag(1));
			}
			DbMaintRecord? maintRecordStored=ListRecords.FirstOrDefault(x => x.MaintRecordNum==num);
			if(maintRecordStored==null) {
				return Problem(404,"not_found","No such completion.");
			}
			if(action=="Correct") {
				CorrectMaintRecordRequest correctMaintRecordRequest=JsonSerializer.Deserialize<CorrectMaintRecordRequest>(body,ApiJson.Options)!;
				ListValues.RemoveAll(x => x.MaintRecordNum==num);
				ListValues.AddRange(correctMaintRecordRequest.Values.Select((x,i) => FromCreate(x,num,i)));
				maintRecordStored.Note=correctMaintRecordRequest.Note;
				maintRecordStored.IsFlagged=correctMaintRecordRequest.Values.Any(x => x.IsFlagged==true);
				if(correctMaintRecordRequest.CorrectiveActions!=null) {
					maintRecordStored.CorrectiveActions=correctMaintRecordRequest.CorrectiveActions;
				}
				if(maintRecordStored.IsFlagged && string.IsNullOrWhiteSpace(maintRecordStored.CorrectiveActions)) {
					return Problem(422,"corrective_actions_required","A flagged completion needs corrective actions.");
				}
				maintRecordStored.UserNumCorrected=UserNum;
				ListAudit.Add(("MaintenanceRecord",maintRecordStored.MaintItemNum,"Maintenance completion corrected"));
			}
			return Json(200,ToApi(maintRecordStored),ETag(1));
		}
		#endregion Answer

		#region Mapping
		private static DbMaintItem FromCreate(MaintItemCreate maintItemCreate,long maintItemNum) {
			return new DbMaintItem { MaintItemNum=maintItemNum,ItemName=maintItemCreate.ItemName,Description=maintItemCreate.Description??"",
				EquipmentNum=maintItemCreate.EquipmentNum??0,
				ScheduleType=ApiMaintenance.ParseEnum<OpenPmsDentalBusiness.EnumMaintScheduleType>(maintItemCreate.ScheduleType,"schedule"),
				IntervalCount=maintItemCreate.IntervalCount??0,
				IntervalUnit=ApiMaintenance.ParseEnum<OpenPmsDentalBusiness.EnumMaintIntervalUnit>(maintItemCreate.IntervalUnit,"unit"),
				Weekdays=maintItemCreate.Weekdays??0,DateAnchor=ApiMaintenance.FromDate(maintItemCreate.DateAnchor),LeadDays=maintItemCreate.LeadDays??0,
				UserNumAssigned=maintItemCreate.UserNumAssigned??0,UserGroupNumAssigned=maintItemCreate.UserGroupNumAssigned??0,IsHidden=maintItemCreate.IsHidden??false };
		}

		private static void ApplyUpdate(DbMaintItem maintItem,JsonObject jsonObject) {
			foreach(KeyValuePair<string,JsonNode?> pair in jsonObject) {
				switch(pair.Key) {
					case "ItemName": maintItem.ItemName=pair.Value!.GetValue<string>(); break;
					case "Description": maintItem.Description=pair.Value!.GetValue<string>(); break;
					case "EquipmentNum": maintItem.EquipmentNum=pair.Value?.GetValue<long>()??0; break;
					case "LeadDays": maintItem.LeadDays=pair.Value!.GetValue<int>(); break;
					case "UserNumAssigned": maintItem.UserNumAssigned=pair.Value?.GetValue<long>()??0; break;
					case "UserGroupNumAssigned": maintItem.UserGroupNumAssigned=pair.Value?.GetValue<long>()??0; break;
					case "IsHidden": maintItem.IsHidden=pair.Value!.GetValue<bool>(); break;
					case "DateAnchor": maintItem.DateAnchor=pair.Value==null ? DateTime.MinValue
						: DateTime.ParseExact(pair.Value.GetValue<string>(),"yyyy-MM-dd",CultureInfo.InvariantCulture); break;
					default: throw new InvalidOperationException("The fake does not update "+pair.Key+".");
				}
			}
		}

		private static DbMaintRecordValue FromCreate(MaintRecordValueCreate maintRecordValueCreate,long maintRecordNum,int itemOrder) {
			return new DbMaintRecordValue { MaintRecordValueNum=maintRecordNum*100+itemOrder,MaintRecordNum=maintRecordNum,
				MaintStepNum=maintRecordValueCreate.MaintStepNum??0,MaintFieldNum=maintRecordValueCreate.MaintFieldNum??0,ItemOrder=itemOrder,
				FieldType=ApiMaintenance.ParseEnum<OpenPmsDentalBusiness.EnumMaintFieldType>(maintRecordValueCreate.FieldType,"type"),
				Label=maintRecordValueCreate.Label??"",Unit=maintRecordValueCreate.Unit??"",ValueText=maintRecordValueCreate.ValueText??"",
				IsFlagged=maintRecordValueCreate.IsFlagged??false };
		}

		public static MaintItem ToApi(DbMaintItem x) {
			return new MaintItem { MaintItemNum=x.MaintItemNum,ItemName=x.ItemName,Description=x.Description,EquipmentNum=x.EquipmentNum==0 ? (long?)null : x.EquipmentNum,
				ScheduleType=x.ScheduleType.ToString(),IntervalCount=x.IntervalCount,IntervalUnit=x.IntervalUnit.ToString(),Weekdays=x.Weekdays,
				DateAnchor=ApiMaintenance.ToDate(x.DateAnchor),LeadDays=x.LeadDays,UserNumAssigned=x.UserNumAssigned==0 ? (long?)null : x.UserNumAssigned,
				UserGroupNumAssigned=x.UserGroupNumAssigned==0 ? (long?)null : x.UserGroupNumAssigned,IsHidden=x.IsHidden,SecUserNumEntry=x.SecUserNumEntry,
				SecDateTEntry=new DateTimeOffset(2026,12,1,8,0,0,TimeSpan.FromHours(-8)) };
		}

		public static MaintStep ToApi(DbMaintStep x) {
			return new MaintStep { MaintStepNum=x.MaintStepNum,MaintItemNum=x.MaintItemNum,ItemOrder=x.ItemOrder,Description=x.Description,ImageFileName=x.ImageFileName };
		}

		public static MaintField ToApi(DbMaintField x) {
			return new MaintField { MaintFieldNum=x.MaintFieldNum,MaintItemNum=x.MaintItemNum,ItemOrder=x.ItemOrder,FieldName=x.FieldName,FieldType=x.FieldType.ToString(),
				Unit=x.Unit,HasMin=x.HasMin,ValueMin=(decimal)x.ValueMin,HasMax=x.HasMax,ValueMax=(decimal)x.ValueMax,IsRequired=x.IsRequired,
				FailingAnswer=x.FailingAnswer.ToString() };
		}

		public static MaintRecord ToApi(DbMaintRecord x) {
			return new MaintRecord { MaintRecordNum=x.MaintRecordNum,MaintItemNum=x.MaintItemNum,DateDone=ApiMaintenance.ToDate(x.DateDone),
				DateDue=ApiMaintenance.ToDate(x.DateDue),UserNum=x.UserNum,Note=x.Note,CorrectiveActions=x.CorrectiveActions,IsFlagged=x.IsFlagged,
				SecDateTEntry=x.SecDateTEntry.Year<1880 ? (DateTimeOffset?)null : new DateTimeOffset(x.SecDateTEntry,TimeSpan.FromHours(-8)),
				UserNumCorrected=x.UserNumCorrected==0 ? (long?)null : x.UserNumCorrected };
		}

		public static MaintRecordValue ToApi(DbMaintRecordValue x) {
			return new MaintRecordValue { MaintRecordValueNum=x.MaintRecordValueNum,MaintRecordNum=x.MaintRecordNum,MaintStepNum=x.MaintStepNum==0 ? (long?)null : x.MaintStepNum,
				MaintFieldNum=x.MaintFieldNum==0 ? (long?)null : x.MaintFieldNum,ItemOrder=x.ItemOrder,FieldType=x.FieldType.ToString(),Label=x.Label,Unit=x.Unit,
				ValueText=x.ValueText,IsFlagged=x.IsFlagged };
		}
		#endregion Mapping

		#region Helpers
		private static long GetLong(Dictionary<string,string> dictQuery,string name) {
			return long.Parse(dictQuery[name],NumberStyles.None,CultureInfo.InvariantCulture);
		}

		private static FakeAnswer Page(List<object> listItems,Dictionary<string,string> dictQuery) {
			int offset=dictQuery.TryGetValue("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0;
			int limit=dictQuery.TryGetValue("Limit",out string? textLimit) ? int.Parse(textLimit,CultureInfo.InvariantCulture) : 100;
			JsonArray jsonArray=new JsonArray();
			foreach(object item in listItems.Skip(offset).Take(limit)) {
				jsonArray.Add(JsonSerializer.SerializeToNode(item,item.GetType(),ApiJson.Options));
			}
			JsonObject jsonObject=new JsonObject {
				["Items"]=jsonArray,
				["Next"]=offset+limit<listItems.Count ? "https://elsewhere.example.com/api/v1/next" : null,
				["ServerDateTime"]="2026-12-04T18:00:00Z",
			};
			return new FakeAnswer { Status=200,Body=jsonObject.ToJsonString() };
		}

		private static Dictionary<string,string> ParseQuery(string query) {
			Dictionary<string,string> dictQuery=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string pair in query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries)) {
				int indexEquals=pair.IndexOf('=');
				dictQuery[Uri.UnescapeDataString(indexEquals<0 ? pair : pair.Substring(0,indexEquals))]=indexEquals<0 ? "" : Uri.UnescapeDataString(pair.Substring(indexEquals+1));
			}
			return dictQuery;
		}

		private static FakeAnswer Json(int status,object value,string eTag) {
			return new FakeAnswer { Status=status,Body=JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options),ETag=eTag };
		}

		private static FakeAnswer Problem(int status,string code,string title) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-maint-"+status,
				Detail="Synthetic detail that must never reach the log." };
			return new FakeAnswer { Status=status,Body=JsonSerializer.Serialize(problem,ApiJson.Options),ContentType="application/problem+json" };
		}
		#endregion Helpers
	}
}
