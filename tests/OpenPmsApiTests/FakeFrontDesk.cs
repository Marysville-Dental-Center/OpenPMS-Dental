// API-1: the fake API's front desk part (docs/specs/openpms-api-mode.md, 3.8), served by FakeApiServer for paths under /frontdesk/: devices with ETags,
// If-Match and 412, partial PUTs with explicit nulls, revoke and unlock, enroll codes, settings with a field this build does not know, staff PINs
// (assigned by the fake, never chosen; the rate limit and its 429 with Retry-After), a PIN for oneself, sessions, paging by Offset and Limit, and
// 403 for a user without Security Admin. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed class FakeFrontDesk {
		private readonly object _lock=new object();
		private readonly Dictionary<long,FrontdeskDevice> _dictDevices=new Dictionary<long,FrontdeskDevice>();
		private readonly Dictionary<long,int> _dictDeviceVersions=new Dictionary<long,int>();
		private readonly List<FrontdeskPin> _listPins=new List<FrontdeskPin>();
		private readonly List<FrontdeskSession> _listSessions=new List<FrontdeskSession>();
		private readonly Dictionary<long,int> _dictNewPinsByUser=new Dictionary<long,int>();
		private JsonObject _jsonObjectSettings;
		private int _settingsVersion=1;
		private long _deviceNumLast;
		private long _pinNumLast;
		private int _pinNext=482913;

		///<summary>Whether capabilities list the front desk part.</summary>
		public bool IsServed { get; set; }
		///<summary>The user with Security Admin; every other user gets 403 for the operations that need it.</summary>
		public long AdminUserNum { get; set; }=1;
		///<summary>New PINs a person may get before 429 too_many_new_pins.</summary>
		public int NewPinsPerHour { get; set; }=5;
		///<summary>The Retry-After seconds of a 429 (FakeApiServer writes the header).</summary>
		public int RetryAfterSeconds { get; set; }=1200;
		///<summary>The next assign makes its PIN and then aborts the connection, as an answer lost on the wire.</summary>
		public bool IsNextAssignAnswerLost { get; set; }
		///<summary>Each list page repeats the last item of the page before (a list that changed between pages).</summary>
		public bool IsPageShifted { get; set; }
		public int CountAssignRequests { get; private set; }
		public int CountListPages { get; private set; }
		public string BodySettingsLast { get; private set; }="";
		public string BodyDeviceLast { get; private set; }="";
		///<summary>Every PIN the fake made, to check the program kept none.</summary>
		public List<string> ListPinsMade { get; }=new List<string>();

		public FakeFrontDesk() {
			_jsonObjectSettings=new JsonObject {
				["StaffIdle"]="00:20:00",
				["StaffMax"]="10:00:00",
				["PatientSelfIdle"]="00:05:00",
				["LockoutFailures"]=5,
				["PracticePinFailureCap"]=300,
				["PracticePinFailureAlert"]=20,
				["NewPinsPerHour"]=5,
				["EndEmployeeSessionAfterPunch"]=true,
				["DevicesActAsUserNum"]=null,
				//A field this build does not know (a newer server's): shown, never sent.
				["FutureSetting"]=7,
			};
		}

		public static SystemPart MakePart() {
			SystemPart systemPart=new SystemPart { Name="frontdesk",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/frontdesk/devices",Since="1.0",
				Operations=FrontDeskOperations.WindowOperationIds.Concat(FrontDeskOperations.PinMeOperationIds).ToList() });
			return systemPart;
		}

		public FrontdeskDevice AddDevice(string name,string state="Active",long? clinicNum=null,params string[] arrayRoles) {
			lock(_lock) {
				_deviceNumLast++;
				FrontdeskDevice frontdeskDevice=new FrontdeskDevice {
					DeviceNum=_deviceNumLast,
					Name=name,
					State=state,
					ClinicNum=clinicNum,
					Roles=arrayRoles.Length==0 ? new List<string> { "StaffSessions","CheckIn" } : arrayRoles.ToList(),
					DateTimeEnrolled=DateTimeOffset.UtcNow.AddDays(-30),
					DateTimeLastSeen=DateTimeOffset.UtcNow.AddMinutes(-5),
				};
				_dictDevices[frontdeskDevice.DeviceNum]=frontdeskDevice;
				_dictDeviceVersions[frontdeskDevice.DeviceNum]=1;
				return frontdeskDevice;
			}
		}

		public void AddPin(long userNum,string name,bool isActive=true) {
			lock(_lock) {
				_pinNumLast++;
				_listPins.Add(new FrontdeskPin { PinNum=_pinNumLast,Kind="Staff",UserNum=userNum,Name=name,IsActive=isActive,
					DateTimeSet=DateTimeOffset.UtcNow.AddDays(-10) });
			}
		}

		public void AddSession(long deviceNum,string staffName) {
			lock(_lock) {
				_listSessions.Add(new FrontdeskSession { SessionNum=900+_listSessions.Count,DeviceNum=deviceNum,Kind="DeviceStaff",StaffName=staffName,
					UserNum=2,IdleTimeout="00:20:00",DateTimeStart=DateTimeOffset.UtcNow.AddMinutes(-12),DateTimeLastActive=DateTimeOffset.UtcNow.AddMinutes(-1),
					ExpiresAt=DateTimeOffset.UtcNow.AddHours(9) });
			}
		}

		///<summary>Changes a device behind the program's back, as another computer would.</summary>
		public void ChangeDeviceElsewhere(long deviceNum) {
			lock(_lock) {
				_dictDeviceVersions[deviceNum]++;
			}
		}

		public void ChangeSettingsElsewhere() {
			lock(_lock) {
				_settingsVersion++;
			}
		}

		public FrontdeskDevice GetDevice(long deviceNum) {
			lock(_lock) {
				return _dictDevices[deviceNum];
			}
		}

		public List<FrontdeskPin> GetPins() {
			lock(_lock) {
				return _listPins.ToList();
			}
		}

		public JsonObject GetSettings() {
			lock(_lock) {
				return (JsonObject)_jsonObjectSettings.DeepClone();
			}
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long userNum) {
			lock(_lock) {
				bool isAdmin=userNum==AdminUserNum;
				Dictionary<string,string> dictQuery=GetQuery(recordedRequest.PathAndQuery);
				if(path=="/frontdesk/pins/Me" && method=="GET") {
					FrontdeskPin? frontdeskPin=_listPins.LastOrDefault(x => x.UserNum==userNum && x.IsActive);
					return FakeApiServer.Json(200,new GetFrontdeskPinMeResponse { HasPin=frontdeskPin!=null,DateTimeSet=frontdeskPin?.DateTimeSet });
				}
				if(path=="/frontdesk/pins/Me/New" && method=="POST") {
					return Assign(userNum,"Example Staff "+userNum.ToString(CultureInfo.InvariantCulture),200);
				}
				if(path=="/frontdesk/settings" && method=="GET") {
					return (200,_jsonObjectSettings.ToJsonString(),SettingsETag(),"application/json",false,false);
				}
				//Everything else needs Security Admin (x-permission: [SecurityAdmin]).
				if(!isAdmin) {
					return FakeApiServer.Problem(403,"not_granted","Not permitted.");
				}
				if(path=="/frontdesk/settings" && method=="PUT") {
					if(recordedRequest.GetHeader("If-Match")!=SettingsETag()) {
						return FakeApiServer.Problem(412,"precondition_failed","The settings changed since they were read.");
					}
					BodySettingsLast=recordedRequest.Body;
					JsonObject jsonObjectChanges=JsonNode.Parse(recordedRequest.Body)!.AsObject();
					if(jsonObjectChanges.TryGetPropertyValue("PracticePinFailureAlert",out JsonNode? jsonNodeAlert) && jsonNodeAlert!=null
						&& jsonNodeAlert.GetValue<int>()>_jsonObjectSettings["PracticePinFailureCap"]!.GetValue<int>())
					{
						return FakeApiServer.Problem(422,"alert_above_cap","The alert threshold cannot be above the cap.");
					}
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectChanges.ToList()) {
						_jsonObjectSettings[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					_settingsVersion++;
					return (200,_jsonObjectSettings.ToJsonString(),SettingsETag(),"application/json",false,false);
				}
				if(path=="/frontdesk/devices" && method=="GET") {
					return Page(_dictDevices.Values.OrderBy(x => x.DeviceNum).ToList(),dictQuery,
						(listItems,next) => new FrontdeskDeviceList { Items=listItems,Next=next,ServerDateTime=DateTimeOffset.UtcNow });
				}
				if(path=="/frontdesk/devices/EnrollCodes" && method=="POST") {
					CreateFrontdeskEnrollCodeResponse createFrontdeskEnrollCodeResponse=new CreateFrontdeskEnrollCodeResponse {
						Code="EXMP-LCDE-2345",ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(10),ActiveDevices=_dictDevices.Count };
					return FakeApiServer.Json(201,createFrontdeskEnrollCodeResponse);
				}
				if(path.StartsWith("/frontdesk/devices/",StringComparison.Ordinal)) {
					string[] arrayParts=path.Substring("/frontdesk/devices/".Length).Split('/');
					long deviceNum=long.Parse(arrayParts[0],CultureInfo.InvariantCulture);
					if(!_dictDevices.TryGetValue(deviceNum,out FrontdeskDevice? frontdeskDevice)) {
						return FakeApiServer.Problem(404,"not_found","No such device.");
					}
					string eTag="\"d"+_dictDeviceVersions[deviceNum].ToString(CultureInfo.InvariantCulture)+"\"";
					if(arrayParts.Length==1 && method=="GET") {
						(int status,string body,string eTagNone,string contentType,bool isReplayed,bool isAbort)=FakeApiServer.Json(200,frontdeskDevice);
						return (status,body,eTag,contentType,isReplayed,isAbort);
					}
					if(arrayParts.Length==1 && method=="PUT") {
						if(recordedRequest.GetHeader("If-Match")!=eTag) {
							return FakeApiServer.Problem(412,"precondition_failed","The device changed since it was read.");
						}
						BodyDeviceLast=recordedRequest.Body;
						JsonObject jsonObject=JsonNode.Parse(recordedRequest.Body)!.AsObject();
						if(jsonObject.Count==0) {
							return FakeApiServer.Problem(400,"validation_failed","Nothing to change (minProperties 1).");
						}
						if(jsonObject.TryGetPropertyValue("Name",out JsonNode? jsonNodeName)) {
							if(jsonNodeName==null) {
								return FakeApiServer.Problem(400,"validation_failed","Name cannot be null.");
							}
							frontdeskDevice.Name=jsonNodeName.GetValue<string>();
						}
						if(jsonObject.TryGetPropertyValue("ClinicNum",out JsonNode? jsonNodeClinic)) {
							frontdeskDevice.ClinicNum=jsonNodeClinic?.GetValue<long>();
						}
						if(jsonObject.TryGetPropertyValue("Roles",out JsonNode? jsonNodeRoles) && jsonNodeRoles!=null) {
							frontdeskDevice.Roles=jsonNodeRoles.AsArray().Select(x => x!.GetValue<string>()).ToList();
						}
						_dictDeviceVersions[deviceNum]++;
						(int status,string body,string eTagNone,string contentType,bool isReplayed,bool isAbort)=FakeApiServer.Json(200,frontdeskDevice);
						return (status,body,"\"d"+_dictDeviceVersions[deviceNum].ToString(CultureInfo.InvariantCulture)+"\"",contentType,isReplayed,isAbort);
					}
					if(arrayParts.Length==2 && arrayParts[1]=="Revoke" && method=="POST") {
						frontdeskDevice.State="Revoked";
						frontdeskDevice.RevokedReason="Administrator";
						frontdeskDevice.DateTimeRevoked=DateTimeOffset.UtcNow;
						_dictDeviceVersions[deviceNum]++;
						return FakeApiServer.Json(200,frontdeskDevice);
					}
					if(arrayParts.Length==2 && arrayParts[1]=="Unlock" && method=="POST") {
						frontdeskDevice.State="Active";
						frontdeskDevice.LockedUntil=null;
						frontdeskDevice.PinFailures=0;
						_dictDeviceVersions[deviceNum]++;
						return FakeApiServer.Json(200,frontdeskDevice);
					}
				}
				if(path=="/frontdesk/pins" && method=="GET") {
					return Page(_listPins.ToList(),dictQuery,
						(listItems,next) => new ListFrontdeskPinsResponse { Items=listItems,Next=next,ServerDateTime=DateTimeOffset.UtcNow });
				}
				if(path=="/frontdesk/pins" && method=="POST") {
					AssignFrontdeskPinRequest assignFrontdeskPinRequest=JsonSerializer.Deserialize<AssignFrontdeskPinRequest>(recordedRequest.Body,ApiJson.Options)!;
					return Assign(assignFrontdeskPinRequest.UserNum,"Example Staff "+assignFrontdeskPinRequest.UserNum.ToString(CultureInfo.InvariantCulture),201);
				}
				if(path.StartsWith("/frontdesk/pins/",StringComparison.Ordinal) && path.EndsWith("/Disable",StringComparison.Ordinal) && method=="POST") {
					long pinNum=long.Parse(path.Split('/')[3],CultureInfo.InvariantCulture);
					FrontdeskPin? frontdeskPin=_listPins.FirstOrDefault(x => x.PinNum==pinNum);
					if(frontdeskPin==null) {
						return FakeApiServer.Problem(404,"not_found","No such PIN.");
					}
					frontdeskPin.IsActive=false;
					_listSessions.RemoveAll(x => x.UserNum==frontdeskPin.UserNum);
					return FakeApiServer.Json(200,frontdeskPin);
				}
				if(path=="/frontdesk/sessions" && method=="GET") {
					return Page(_listSessions.ToList(),dictQuery,
						(listItems,next) => new ListFrontdeskSessionsResponse { Items=listItems,Next=next,ServerDateTime=DateTimeOffset.UtcNow });
				}
				return FakeApiServer.Problem(404,"not_found","No such front desk path.");
			}
		}

		private string SettingsETag() {
			return "\"s"+_settingsVersion.ToString(CultureInfo.InvariantCulture)+"\"";
		}

		///<summary>A PIN made as the specification says: random-looking, six digits, the person's old one disabled, at most NewPinsPerHour.</summary>
		private (int,string,string,string,bool,bool) Assign(long userNum,string name,int status) {
			CountAssignRequests++;
			_dictNewPinsByUser.TryGetValue(userNum,out int countMade);
			if(countMade>=NewPinsPerHour) {
				return FakeApiServer.Problem(429,FrontDeskMessages.CodeTooManyNewPins,"Too many new PINs for this person.");
			}
			_dictNewPinsByUser[userNum]=countMade+1;
			foreach(FrontdeskPin frontdeskPinOld in _listPins.Where(x => x.UserNum==userNum)) {
				frontdeskPinOld.IsActive=false;
			}
			_pinNext+=104729;
			string pin=(_pinNext%900000+100000).ToString(CultureInfo.InvariantCulture);
			ListPinsMade.Add(pin);
			_pinNumLast++;
			FrontdeskPin frontdeskPin=new FrontdeskPin { PinNum=_pinNumLast,Kind="Staff",UserNum=userNum,Name=name,IsActive=true,DateTimeSet=DateTimeOffset.UtcNow };
			_listPins.Add(frontdeskPin);
			FrontdeskPinAssigned frontdeskPinAssigned=new FrontdeskPinAssigned { PinNum=frontdeskPin.PinNum,Kind="Staff",UserNum=userNum,Name=name,
				IsActive=true,DateTimeSet=frontdeskPin.DateTimeSet,Pin=pin };
			if(IsNextAssignAnswerLost) {
				IsNextAssignAnswerLost=false;
				return (0,"","","",false,true);
			}
			return FakeApiServer.Json(status,frontdeskPinAssigned);
		}

		private (int,string,string,string,bool,bool) Page<TItem>(List<TItem> listAll,Dictionary<string,string> dictQuery,Func<List<TItem>,string?,object> funcPage) {
			CountListPages++;
			int offset=dictQuery.TryGetValue("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0;
			int limit=dictQuery.TryGetValue("Limit",out string? textLimit) ? int.Parse(textLimit,CultureInfo.InvariantCulture) : 100;
			if(limit<1 || limit>1000) {
				return FakeApiServer.Problem(400,"validation_failed","Limit is 1 to 1000.");
			}
			int start=IsPageShifted && offset>0 ? offset-1 : offset;
			List<TItem> listPage=listAll.Skip(start).Take(limit).ToList();
			string? next=offset+limit<listAll.Count ? "/api/v1/next?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture) : null;
			//Next is required and null on the last page: written, as the specification has it (the JSON options leave nulls out).
			JsonObject jsonObjectPage=JsonSerializer.SerializeToNode(funcPage(listPage,next),ApiJson.Options)!.AsObject();
			if(!jsonObjectPage.ContainsKey("Next")) {
				jsonObjectPage["Next"]=null;
			}
			return (200,jsonObjectPage.ToJsonString(),"","application/json",false,false);
		}

		private static Dictionary<string,string> GetQuery(string pathAndQuery) {
			Dictionary<string,string> dictQuery=new Dictionary<string,string>(StringComparer.Ordinal);
			int index=pathAndQuery.IndexOf('?');
			if(index<0) {
				return dictQuery;
			}
			foreach(string pair in pathAndQuery.Substring(index+1).Split('&')) {
				string[] arrayPair=pair.Split('=');
				dictQuery[Uri.UnescapeDataString(arrayPair[0])]=arrayPair.Length>1 ? Uri.UnescapeDataString(arrayPair[1]) : "";
			}
			return dictQuery;
		}
	}
}
