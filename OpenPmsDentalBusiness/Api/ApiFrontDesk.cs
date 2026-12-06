// Front Desk Devices through the OpenPMS API: the practice's shared devices, their enroll codes, the front desk settings, the staff PINs and the
// open device sessions, and a new PIN for oneself or (Security Admin) for another user. Package API-1 (docs/specs/openpms-api-mode.md, 3.8).
// API-owned data: no table of the program moves, nothing here reads or writes the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The operations each front desk window needs; the server must list them all (ApiRouting.IsServed) for the window to work.</summary>
	public static class FrontDeskOperations {
		///<summary>Setup > Front Desk Devices.</summary>
		public static IReadOnlyList<string> WindowOperationIds { get; }=new[] {
			ApiOperations.ListFrontdeskDevices,ApiOperations.GetFrontdeskDevice,ApiOperations.UpdateFrontdeskDevice,ApiOperations.RevokeFrontdeskDevice,
			ApiOperations.UnlockFrontdeskDevice,ApiOperations.CreateFrontdeskEnrollCode,ApiOperations.GetFrontdeskSettings,
			ApiOperations.UpdateFrontdeskSettings,ApiOperations.ListFrontdeskPins,ApiOperations.AssignFrontdeskPin,ApiOperations.DisableFrontdeskPin,
			ApiOperations.ListFrontdeskSessions,
		}.Select(x => x.OperationId).ToArray();

		///<summary>File > Get a new PIN for the shared devices.</summary>
		public static IReadOnlyList<string> PinMeOperationIds { get; }=new[] { ApiOperations.GetFrontdeskPinMe,ApiOperations.AssignFrontdeskPinMe }
			.Select(x => x.OperationId).ToArray();

		///<summary>The device roles the API offers. TimeClock is deprecated and not offered (the specification, 2026-11-29); a role a device already
		///has is kept when it is edited.</summary>
		public static IReadOnlyList<string> RolesOffered { get; }=new[] { "StaffSessions","CheckIn" };
	}

	///<summary>A PIN the API has just made, shown once (3.8). The window that shows it holds this object while it is open and drops it when it closes;
	///nothing else keeps it, logs it or copies it. ToString never shows the PIN.</summary>
	public sealed class FrontDeskNewPin {
		public string Pin { get; }
		public string Name { get; }
		public long? UserNum { get; }
		public DateTimeOffset? DateTimeSet { get; }

		public FrontDeskNewPin(string pin,string name,long? userNum,DateTimeOffset? dateTimeSet) {
			Pin=pin;
			Name=name;
			UserNum=userNum;
			DateTimeSet=dateTimeSet;
		}

		///<summary>The PIN as the window shows it: in groups of three digits ("482 913").</summary>
		public string GetPinGrouped() {
			if(Pin.Length!=6) {
				return Pin;
			}
			return Pin.Substring(0,3)+" "+Pin.Substring(3);
		}

		public override string ToString() {
			return "A new PIN for "+Name;
		}
	}

	///<summary>A one-time enroll code for a new device, shown once with its expiry.</summary>
	public sealed class FrontDeskEnrollCode {
		public string Code { get; }
		public DateTimeOffset ExpiresAt { get; }
		///<summary>How long the code works, counted as a session's token is (3.5): ExpiresAt minus the answer's Date (or the time it arrived), so the
		///workstation's clock does not matter.</summary>
		public TimeSpan Lifetime { get; }
		public int? ActiveDevices { get; }

		public FrontDeskEnrollCode(string code,DateTimeOffset expiresAt,TimeSpan lifetime,int? activeDevices) {
			Code=code;
			ExpiresAt=expiresAt;
			Lifetime=lifetime<TimeSpan.Zero ? TimeSpan.Zero : lifetime;
			ActiveDevices=activeDevices;
		}

		///<summary>"in 10 minutes", "in a minute", "in less than a minute".</summary>
		public string GetLifetimeText() {
			int minutes=(int)Math.Round(Lifetime.TotalMinutes);
			if(minutes<1) {
				return "in less than a minute";
			}
			return minutes==1 ? "in a minute" : "in "+minutes.ToString(CultureInfo.CurrentCulture)+" minutes";
		}
	}

	///<summary>A list read from the API page by page: its items without duplicates, and whether it was cut at ApiFrontDesk.MaxPages pages.</summary>
	public sealed class FrontDeskList<T> {
		public List<T> Items { get; }
		public bool IsCut { get; }

		public FrontDeskList(List<T> listItems,bool isCut) {
			Items=listItems;
			IsCut=isCut;
		}
	}

	///<summary>The API's front desk operations for the signed-in user's session (3.8), one method per operation, synchronous (the windows call them on a
	///background thread). Throws ApiException; FrontDeskMessages turns it into what the window says. Keeps nothing but the ETags of what it read, in
	///the connection's ApiETags; never a PIN or an enroll code.</summary>
	public sealed class ApiFrontDesk {
		///<summary>Items asked for per page (the specification's largest Limit).</summary>
		public const int PageLimit=1000;
		///<summary>Pages read at most per list.</summary>
		public const int MaxPages=10;
		public const string ResourceSettings="/frontdesk/settings";
		private readonly Func<ApiSession> _funcSession;
		private readonly ApiETags _apiETags;

		///<summary>funcSession returns the signed-in user's session (ApiConnection.GetSession in the program).</summary>
		public ApiFrontDesk(Func<ApiSession> funcSession,ApiETags apiETags) {
			_funcSession=funcSession;
			_apiETags=apiETags;
		}

		public static string GetResourceDevice(long deviceNum) {
			return "/frontdesk/devices/"+deviceNum.ToString(CultureInfo.InvariantCulture);
		}

		private ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return _funcSession().Send<T>(apiCall);
		}

		private static Dictionary<string,long> PathValue(string name,long value) {
			return new Dictionary<string,long> { { name,value } };
		}

		public SystemCapabilities GetCapabilities() {
			return Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
		}

		///<summary>Every page of a list, read with Offset and Limit until Next is null (the transport never follows a link); at most MaxPages pages.
		///An item seen twice (the list changed between pages) is kept once, by its key.</summary>
		private FrontDeskList<TItem> ReadAll<TPage,TItem>(ApiOperation apiOperation,List<KeyValuePair<string,string>> listQuery,
			Func<TPage,List<TItem>> funcItems,Func<TPage,string?> funcNext,Func<TItem,long> funcKey) where TPage:class
		{
			List<TItem> listItems=new List<TItem>();
			HashSet<long> hashSetKeys=new HashSet<long>();
			int offset=0;
			for(int page=0;page<MaxPages;page++) {
				List<KeyValuePair<string,string>> listQueryPage=new List<KeyValuePair<string,string>>(listQuery);
				listQueryPage.Add(new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)));
				listQueryPage.Add(new KeyValuePair<string,string>("Limit",PageLimit.ToString(CultureInfo.InvariantCulture)));
				TPage value=Send<TPage>(new ApiCall(apiOperation) { Query=listQueryPage }).Value!;
				List<TItem> listPage=funcItems(value);
				listItems.AddRange(listPage.Where(x => hashSetKeys.Add(funcKey(x))));
				if(string.IsNullOrEmpty(funcNext(value)) || listPage.Count==0) {
					return new FrontDeskList<TItem>(listItems,false);
				}
				offset+=listPage.Count;
			}
			ApiLog.Write(apiOperation.OperationId+": more than "+MaxPages+" pages; the first "+listItems.Count+" items are shown.");
			return new FrontDeskList<TItem>(listItems,true);
		}

		///<summary>The shared devices, revoked ones too (the window filters them).</summary>
		public FrontDeskList<FrontdeskDevice> ListDevices() {
			return ReadAll<FrontdeskDeviceList,FrontdeskDevice>(ApiOperations.ListFrontdeskDevices,new List<KeyValuePair<string,string>>(),
				x => x.Items,x => x.Next,x => x.DeviceNum);
		}

		///<summary>One device, read alone for its ETag (objects in a list have none, 3.3), which UpdateDevice sends as If-Match.</summary>
		public FrontdeskDevice GetDevice(long deviceNum) {
			ApiResponse<FrontdeskDevice> apiResponse=Send<FrontdeskDevice>(new ApiCall(ApiOperations.GetFrontdeskDevice) {
				PathValues=PathValue("DeviceNum",deviceNum) });
			_apiETags.Remember(GetResourceDevice(deviceNum),apiResponse.ETag);
			return apiResponse.Value!;
		}

		///<summary>Renames a device or changes its clinic or roles, sending only what changed (null leaves a field as it is; isClinicCleared sends
		///ClinicNum null, no clinic). The device must have been read with GetDevice. Returns the device as saved.</summary>
		public FrontdeskDevice UpdateDevice(long deviceNum,string? name,long? clinicNum,bool isClinicCleared,List<string>? listRoles) {
			UpdateFrontdeskDeviceRequest updateFrontdeskDeviceRequest=new UpdateFrontdeskDeviceRequest {
				Name=name,
				ClinicNum=isClinicCleared ? null : clinicNum,
				Roles=listRoles,
			};
			List<string> listNullFields=new List<string>();
			if(isClinicCleared) {
				listNullFields.Add("ClinicNum");
			}
			if(name==null && listRoles==null && clinicNum==null && !isClinicCleared) {
				throw new ArgumentException("Nothing to change.");
			}
			string resource=GetResourceDevice(deviceNum);
			ApiResponse<FrontdeskDevice> apiResponse=Send<FrontdeskDevice>(new ApiCall(ApiOperations.UpdateFrontdeskDevice) {
				PathValues=PathValue("DeviceNum",deviceNum),
				Body=updateFrontdeskDeviceRequest,
				NullFields=listNullFields,
				IfMatch=_apiETags.Get(resource),
			});
			_apiETags.Remember(resource,apiResponse.ETag);
			return apiResponse.Value!;
		}

		///<summary>Revokes a device: its tokens and sessions stop working at once.</summary>
		public FrontdeskDevice RevokeDevice(long deviceNum) {
			_apiETags.Forget(GetResourceDevice(deviceNum));
			return Send<FrontdeskDevice>(new ApiCall(ApiOperations.RevokeFrontdeskDevice) { PathValues=PathValue("DeviceNum",deviceNum) }).Value!;
		}

		///<summary>Lifts a device's lock and clears its failure counts.</summary>
		public FrontdeskDevice UnlockDevice(long deviceNum) {
			_apiETags.Forget(GetResourceDevice(deviceNum));
			return Send<FrontdeskDevice>(new ApiCall(ApiOperations.UnlockFrontdeskDevice) { PathValues=PathValue("DeviceNum",deviceNum) }).Value!;
		}

		///<summary>A one-time code to enroll a new device, which may carry its name, clinic and roles.</summary>
		public FrontDeskEnrollCode CreateEnrollCode(string? name,long? clinicNum,List<string> listRoles) {
			CreateFrontdeskEnrollCodeRequest createFrontdeskEnrollCodeRequest=new CreateFrontdeskEnrollCodeRequest {
				Name=string.IsNullOrWhiteSpace(name) ? null : name!.Trim(),
				ClinicNum=clinicNum,
				Roles=listRoles,
			};
			ApiResponse<CreateFrontdeskEnrollCodeResponse> apiResponse=Send<CreateFrontdeskEnrollCodeResponse>(
				new ApiCall(ApiOperations.CreateFrontdeskEnrollCode) { Body=createFrontdeskEnrollCodeRequest,IsAnswerSecret=true });
			CreateFrontdeskEnrollCodeResponse createFrontdeskEnrollCodeResponse=apiResponse.Value!;
			TimeSpan timeSpanLifetime=createFrontdeskEnrollCodeResponse.ExpiresAt-(apiResponse.Date??apiResponse.ReceivedAt);
			return new FrontDeskEnrollCode(ApiTransport.CleanText(createFrontdeskEnrollCodeResponse.Code,20),createFrontdeskEnrollCodeResponse.ExpiresAt,
				timeSpanLifetime,createFrontdeskEnrollCodeResponse.ActiveDevices);
		}

		///<summary>The front desk settings, with fields this build does not know in ExtensionData; their ETag is kept for UpdateSettings.</summary>
		public FrontdeskSettings GetSettings() {
			ApiResponse<FrontdeskSettings> apiResponse=Send<FrontdeskSettings>(new ApiCall(ApiOperations.GetFrontdeskSettings));
			_apiETags.Remember(ResourceSettings,apiResponse.ETag);
			return apiResponse.Value!;
		}

		///<summary>Saves the changed settings only (frontdeskSettingsChanges has the changed fields, listNullFields those set to no value), with the
		///ETag GetSettings read. Returns the settings as saved, whose ETag is kept.</summary>
		public FrontdeskSettings UpdateSettings(FrontdeskSettings frontdeskSettingsChanges,IReadOnlyCollection<string> listNullFields) {
			if(frontdeskSettingsChanges.ExtensionData!=null && frontdeskSettingsChanges.ExtensionData.Count>0) {
				throw new ArgumentException("A field this version of Open PMS does not know is never sent.");
			}
			ApiResponse<FrontdeskSettings> apiResponse=Send<FrontdeskSettings>(new ApiCall(ApiOperations.UpdateFrontdeskSettings) {
				Body=frontdeskSettingsChanges,
				NullFields=listNullFields,
				IfMatch=_apiETags.Get(ResourceSettings),
			});
			_apiETags.Remember(ResourceSettings,apiResponse.ETag);
			return apiResponse.Value!;
		}

		///<summary>Who has a shared-device PIN (never the PINs).</summary>
		public FrontDeskList<FrontdeskPin> ListPins() {
			return ReadAll<ListFrontdeskPinsResponse,FrontdeskPin>(ApiOperations.ListFrontdeskPins,new List<KeyValuePair<string,string>>(),
				x => x.Items,x => x.Next,x => x.PinNum);
		}

		///<summary>Disables a PIN; the person's device sessions end.</summary>
		public FrontdeskPin DisablePin(long pinNum) {
			return Send<FrontdeskPin>(new ApiCall(ApiOperations.DisableFrontdeskPin) { PathValues=PathValue("PinNum",pinNum) }).Value!;
		}

		///<summary>The open sessions on the shared devices.</summary>
		public FrontDeskList<FrontdeskSession> ListSessions() {
			return ReadAll<ListFrontdeskSessionsResponse,FrontdeskSession>(ApiOperations.ListFrontdeskSessions,new List<KeyValuePair<string,string>>(),
				x => x.Items,x => x.Next,x => x.SessionNum);
		}

		///<summary>The active staff PIN record of a user among all pages of the PIN list, or null when the user has none.</summary>
		public static FrontdeskPin? FindActiveStaffPin(IEnumerable<FrontdeskPin> listPins,long userNum) {
			return listPins.Where(x => x.Kind=="Staff" && x.UserNum==userNum && x.IsActive).OrderByDescending(x => x.DateTimeSet).FirstOrDefault();
		}

		///<summary>Whether the signed-in user has a shared-device PIN, and since when (never the PIN).</summary>
		public GetFrontdeskPinMeResponse GetPinMe() {
			return Send<GetFrontdeskPinMeResponse>(new ApiCall(ApiOperations.GetFrontdeskPinMe)).Value!;
		}

		///<summary>A new PIN for the signed-in user, made by the API and shown once. Sent once: the API keeps no answer to replay, so the transport does
		///not retry it after a lost answer.</summary>
		public FrontDeskNewPin AssignPinMe() {
			ApiCall apiCall=new ApiCall(ApiOperations.AssignFrontdeskPinMe) { IsRetryAllowed=false,IsAnswerSecret=true };
			return ToNewPin(apiCall.Operation,Send<FrontdeskPinAssigned>(apiCall).Value!);
		}

		///<summary>Security Admin: a new PIN for another staff member, shown once to the administrator. Sent once, as AssignPinMe.</summary>
		public FrontDeskNewPin AssignPin(long userNum) {
			ApiCall apiCall=new ApiCall(ApiOperations.AssignFrontdeskPin) { Body=new AssignFrontdeskPinRequest { UserNum=userNum },IsRetryAllowed=false,
				IsAnswerSecret=true };
			return ToNewPin(apiCall.Operation,Send<FrontdeskPinAssigned>(apiCall).Value!);
		}

		///<summary>The PIN of the answer, refused unless it is the specification's six digits (an answer is untrusted input).</summary>
		private static FrontDeskNewPin ToNewPin(ApiOperation apiOperation,FrontdeskPinAssigned frontdeskPinAssigned) {
			string pin=frontdeskPinAssigned.Pin??"";
			if(pin.Length!=6 || !pin.All(x => x>='0' && x<='9')) {
				throw new ApiException(apiOperation.OperationId,200,"invalid_answer","",
					"The OpenPMS API's answer has no PIN of six digits.");
			}
			return new FrontDeskNewPin(pin,ApiTransport.CleanText(frontdeskPinAssigned.Name,100),frontdeskPinAssigned.UserNum,
				frontdeskPinAssigned.DateTimeSet);
		}
	}

	///<summary>What the front desk windows say for a failure (3.3 and 3.8): the API's problem details, already turned into a message by the transport,
	///with the front desk cases in words of their own.</summary>
	public static class FrontDeskMessages {
		public const string CodeTooManyNewPins="too_many_new_pins";

		///<summary>The message for a failure of an operation about what ("device", "PIN"; "settings" for the front desk settings). address is the API's,
		///for the message when it is not answering.</summary>
		public static string Get(ApiException apiException,string what,string address) {
			if(apiException is ApiUnavailableException) {
				return "The OpenPMS API at "+address+" is not answering; Front Desk Devices cannot be used until it is back.";
			}
			if(apiException is ApiPreconditionFailedException) {
				if(what=="settings") {
					return "The front desk settings were changed on another computer. Click Reload to see the change, then make yours again.";
				}
				return ApiPreconditionFailedException.GetUserMessage(what);
			}
			if(apiException.Status==404) {
				return "This "+what+" is no longer there: it was removed on another computer. Click Refresh.";
			}
			if(apiException.Status==403 && apiException.Code=="staff_required") {
				return "The OpenPMS API makes new PINs only for staff signed in to Open PMS.";
			}
			if(apiException.Status==429 && apiException.Code==CodeTooManyNewPins) {
				return "No more new PINs can be made for this person for now (the front desk setting New PINs per hour). Try again "
					+GetWait(apiException.RetryAfterSeconds)+".";
			}
			if(apiException.Status==429) {
				return "The OpenPMS API is busy. Try again "+GetWait(apiException.RetryAfterSeconds)+".";
			}
			if(apiException.RequestId!="" && apiException.Status>=500) {
				return apiException.Message+" (request "+apiException.RequestId+")";
			}
			return apiException.Message;
		}

		///<summary>The message when a new PIN was asked for and no answer came: a PIN may have been made and not shown.</summary>
		public static string GetForNewPin(ApiException apiException,string address) {
			if(apiException is ApiUnavailableException) {
				return "The OpenPMS API at "+address+" did not answer. If it made a new PIN, the PIN was not shown and the old one may no longer work: "
					+"get a new PIN again.";
			}
			return Get(apiException,"PIN",address);
		}

		///<summary>"in 3 minutes" from Retry-After seconds, "later" without one.</summary>
		public static string GetWait(int? retryAfterSeconds) {
			if(retryAfterSeconds==null || retryAfterSeconds<=0) {
				return "later";
			}
			int minutes=(retryAfterSeconds.Value+59)/60;
			return minutes==1 ? "in a minute" : "in "+minutes.ToString(CultureInfo.CurrentCulture)+" minutes";
		}
	}

	///<summary>Times as a person reads them (3.8): in the practice's time zone from capabilities when Windows knows it, else the computer's.</summary>
	public sealed class ApiPracticeTime {
		///<summary>The longest time zone name taken from the server.</summary>
		public const int MaxZoneNameLength=64;
		public TimeZoneInfo TimeZone { get; }
		///<summary>False when the practice's zone was not found and the computer's is used (the window says so).</summary>
		public bool IsPracticeZone { get; }

		public ApiPracticeTime(TimeZoneInfo timeZoneInfo,bool isPracticeZone) {
			TimeZone=timeZoneInfo;
			IsPracticeZone=isPracticeZone;
		}

		///<summary>The practice's time zone by its IANA name ("America/Los_Angeles"), or the computer's when the name is empty, not a zone name, or
		///unknown. The program runs in NLS mode (Directory.Build.Net.props, System.Globalization.UseNls), in which .NET does not convert IANA names,
		///so Windows' own ICU (icu.dll, Windows 10 1903 and later) gives the Windows zone.</summary>
		public static ApiPracticeTime FromName(string? timeZoneName) {
			string name=(timeZoneName??"").Trim();
			if(!IsZoneName(name)) {
				return new ApiPracticeTime(TimeZoneInfo.Local,false);
			}
			if(TimeZoneInfo.TryFindSystemTimeZoneById(name,out TimeZoneInfo? timeZoneInfo)) {
				return new ApiPracticeTime(timeZoneInfo,true);
			}
			string windowsId=GetWindowsZoneId(name);
			if(windowsId!="" && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId,out timeZoneInfo)) {
				return new ApiPracticeTime(timeZoneInfo,true);
			}
			ApiLog.Write("The practice's time zone "+name+" is not known on this computer; times are shown in the computer's.");
			return new ApiPracticeTime(TimeZoneInfo.Local,false);
		}

		///<summary>A zone name from the server: 1 to MaxZoneNameLength letters, digits, '/', '_', '+' and '-'.</summary>
		public static bool IsZoneName(string name) {
			if(name.Length==0 || name.Length>MaxZoneNameLength) {
				return false;
			}
			return name.All(c => (c>='A' && c<='Z') || (c>='a' && c<='z') || (c>='0' && c<='9') || c=='/' || c=='_' || c=='+' || c=='-');
		}

		///<summary>The Windows zone of an IANA name from Windows' ICU, or "" when ICU is not there or does not know it.</summary>
		public static string GetWindowsZoneId(string ianaName) {
			char[] arrayWindowsId=new char[128];
			int status=0;
			int length;
			try {
				length=NativeMethods.ucal_getWindowsTimeZoneID(ianaName,ianaName.Length,arrayWindowsId,arrayWindowsId.Length,ref status);
			}
			catch(Exception ex) when(ex is DllNotFoundException || ex is EntryPointNotFoundException) {
				return "";
			}
			if(status>0 || length<=0 || length>arrayWindowsId.Length) {
				return "";
			}
			return new string(arrayWindowsId,0,length);
		}

		private static class NativeMethods {
			///<summary>ICU's ucal_getWindowsTimeZoneID (icu.dll in System32): UChar is UTF-16; a UErrorCode above 0 is a failure.</summary>
			[System.Runtime.InteropServices.DllImport("icu.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true,
				CallingConvention=System.Runtime.InteropServices.CallingConvention.Cdecl)]
			[System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
			internal static extern int ucal_getWindowsTimeZoneID(string id,int len,[System.Runtime.InteropServices.Out] char[] winid,int winidCapacity,
				ref int status);
		}

		public DateTime ToPractice(DateTimeOffset dateTimeOffset) {
			return TimeZoneInfo.ConvertTime(dateTimeOffset,TimeZone).DateTime;
		}

		///<summary>Date and time in the current culture's short format; "" for none.</summary>
		public string Format(DateTimeOffset? dateTimeOffset) {
			if(dateTimeOffset==null) {
				return "";
			}
			return ToPractice(dateTimeOffset.Value).ToString("g",CultureInfo.CurrentCulture);
		}

		public string FormatDate(DateTimeOffset? dateTimeOffset) {
			if(dateTimeOffset==null) {
				return "";
			}
			return ToPractice(dateTimeOffset.Value).ToString("d",CultureInfo.CurrentCulture);
		}

		public string FormatTime(DateTimeOffset dateTimeOffset) {
			return ToPractice(dateTimeOffset).ToString("t",CultureInfo.CurrentCulture);
		}

		///<summary>What a window says under its times when the practice's zone was not found; "" when it was.</summary>
		public string GetNote() {
			return IsPracticeZone ? "" : "Times are in this computer's time zone.";
		}
	}

	///<summary>A device change: only what differs from the device as read (null: unchanged); IsClinicCleared sets no clinic.</summary>
	public sealed class FrontDeskDeviceChange {
		public string? Name { get; set; }
		public List<string>? Roles { get; set; }
		public long? ClinicNum { get; set; }
		public bool IsClinicCleared { get; set; }

		public bool IsEmpty {
			get {
				return Name==null && Roles==null && ClinicNum==null && !IsClinicCleared;
			}
		}

		///<summary>What changed from frontdeskDevice to the values entered.</summary>
		public static FrontDeskDeviceChange Get(FrontdeskDevice frontdeskDevice,string name,bool isStaffSessions,bool isCheckIn,bool hasClinics,long? clinicNum) {
			FrontDeskDeviceChange frontDeskDeviceChange=new FrontDeskDeviceChange();
			string nameTrimmed=name.Trim();
			if(nameTrimmed!=frontdeskDevice.Name) {
				frontDeskDeviceChange.Name=nameTrimmed;
			}
			List<string> listRoles=frontdeskDevice.Roles.Where(x => !FrontDeskOperations.RolesOffered.Contains(x)).ToList();
			if(isStaffSessions) {
				listRoles.Add("StaffSessions");
			}
			if(isCheckIn) {
				listRoles.Add("CheckIn");
			}
			if(!new HashSet<string>(listRoles).SetEquals(frontdeskDevice.Roles)) {
				frontDeskDeviceChange.Roles=listRoles;
			}
			if(hasClinics) {
				long? clinicNumOld=frontdeskDevice.ClinicNum>0 ? frontdeskDevice.ClinicNum : null;
				if(clinicNum!=clinicNumOld) {
					if(clinicNum==null) {
						frontDeskDeviceChange.IsClinicCleared=true;
					}
					else {
						frontDeskDeviceChange.ClinicNum=clinicNum;
					}
				}
			}
			return frontDeskDeviceChange;
		}
	}

	///<summary>A choice of a list: a clinic or a user, by its number, with the name shown; IsHidden for a user who is hidden.</summary>
	public sealed class FrontDeskChoice {
		public long Num { get; }
		public string Name { get; }
		public bool IsHidden { get; }

		public FrontDeskChoice(long num,string name,bool isHidden=false) {
			Num=num;
			Name=name;
			IsHidden=isHidden;
		}

		public override string ToString() {
			return Name;
		}
	}

	///<summary>The text of the front desk windows' grids and lines (3.8), from the API's objects: the server's texts bounded and without control
	///characters, times in the practice's zone, clinics and users by their names. No window, so the tests check it.</summary>
	public static class FrontDeskText {
		///<summary>A name from the server as a person reads it: at most 100 characters, no control characters.</summary>
		public static string GetName(string? name) {
			return ApiTransport.CleanText(name,100);
		}

		public static string GetRole(string role) {
			switch(role) {
				case "StaffSessions":
					return "Staff sign-in";
				case "CheckIn":
					return "Patient check-in";
				case "TimeClock":
					return "Time clock (not offered)";
				default:
					return ApiTransport.CleanText(role,40);
			}
		}

		public static string GetRoles(IEnumerable<string>? roles) {
			return string.Join(", ",(roles??Enumerable.Empty<string>()).Select(GetRole));
		}

		public static string GetState(FrontdeskDevice frontdeskDevice) {
			switch(frontdeskDevice.State) {
				case "Active":
					return "Active";
				case "Locked":
					return "Locked";
				case "Revoked":
					return frontdeskDevice.RevokedReason=="Unused" ? "Revoked (unused)" : "Revoked";
				default:
					return ApiTransport.CleanText(frontdeskDevice.State,30);
			}
		}

		///<summary>The clinic's name, "None" for no clinic, or "Clinic N" for one this computer does not list.</summary>
		public static string GetClinic(long? clinicNum,IEnumerable<FrontDeskChoice> listClinics) {
			if(clinicNum==null || clinicNum<=0) {
				return "None";
			}
			FrontDeskChoice? frontDeskChoice=listClinics.FirstOrDefault(x => x.Num==clinicNum);
			return frontDeskChoice?.Name??"Clinic "+clinicNum.Value.ToString(CultureInfo.CurrentCulture);
		}

		///<summary>The device grid's cells: name, clinic (when clinics are on), roles, state, locked until, last seen, enrolled.</summary>
		public static List<string> GetDeviceCells(FrontdeskDevice frontdeskDevice,ApiPracticeTime apiPracticeTime,bool hasClinics,
			IEnumerable<FrontDeskChoice> listClinics)
		{
			List<string> listCells=new List<string>();
			listCells.Add(ApiTransport.CleanText(frontdeskDevice.Name,100));
			if(hasClinics) {
				listCells.Add(GetClinic(frontdeskDevice.ClinicNum,listClinics));
			}
			listCells.Add(GetRoles(frontdeskDevice.Roles));
			listCells.Add(GetState(frontdeskDevice));
			listCells.Add(frontdeskDevice.State=="Locked" ? apiPracticeTime.Format(frontdeskDevice.LockedUntil) : "");
			listCells.Add(apiPracticeTime.Format(frontdeskDevice.DateTimeLastSeen));
			listCells.Add(apiPracticeTime.FormatDate(frontdeskDevice.DateTimeEnrolled));
			return listCells;
		}

		///<summary>The PIN grid's cells: name, kind, active, set. Never a PIN: the API's PIN record has none.</summary>
		public static List<string> GetPinCells(FrontdeskPin frontdeskPin,ApiPracticeTime apiPracticeTime) {
			return new List<string> {
				ApiTransport.CleanText(frontdeskPin.Name,100),
				frontdeskPin.Kind=="Employee" ? "Time clock" : "Staff",
				frontdeskPin.IsActive ? "Yes" : "No",
				apiPracticeTime.Format(frontdeskPin.DateTimeSet),
			};
		}

		public static string GetSessionKind(FrontdeskSession frontdeskSession) {
			switch(frontdeskSession.Kind) {
				case "DeviceStaff":
					return "Staff";
				case "DevicePatient":
					return frontdeskSession.Mode=="Chairside" ? "Patient, chairside" : "Patient, check-in";
				case "DeviceEmployee":
					return "Time clock";
				default:
					return ApiTransport.CleanText(frontdeskSession.Kind,30);
			}
		}

		///<summary>Who a session is for: the staff member, the patient's first name (with the staff present at the chair), the employee.</summary>
		public static string GetSessionWho(FrontdeskSession frontdeskSession) {
			string staff=ApiTransport.CleanText(frontdeskSession.StaffName,100);
			switch(frontdeskSession.Kind) {
				case "DeviceStaff":
					return staff;
				case "DevicePatient":
					string patient=ApiTransport.CleanText(frontdeskSession.FirstName,100);
					return staff=="" ? patient : patient+" (with "+staff+")";
				case "DeviceEmployee":
					return ApiTransport.CleanText(frontdeskSession.EmployeeName,100);
				default:
					return staff;
			}
		}

		///<summary>The session grid's cells: device, kind, who, started, last active, ends.</summary>
		public static List<string> GetSessionCells(FrontdeskSession frontdeskSession,ApiPracticeTime apiPracticeTime,
			IEnumerable<FrontdeskDevice> listDevices)
		{
			FrontdeskDevice? frontdeskDevice=listDevices.FirstOrDefault(x => x.DeviceNum==frontdeskSession.DeviceNum);
			return new List<string> {
				frontdeskDevice==null ? "Device "+frontdeskSession.DeviceNum.ToString(CultureInfo.CurrentCulture) : ApiTransport.CleanText(frontdeskDevice.Name,100),
				GetSessionKind(frontdeskSession),
				GetSessionWho(frontdeskSession),
				apiPracticeTime.Format(frontdeskSession.DateTimeStart),
				apiPracticeTime.Format(frontdeskSession.DateTimeLastActive),
				apiPracticeTime.Format(frontdeskSession.ExpiresAt),
			};
		}

		///<summary>What the PIN window says about a person's PIN before a new one is made.</summary>
		public static string GetPinState(bool isSelf,string name,bool hasPin,DateTimeOffset? dateTimeSet,ApiPracticeTime apiPracticeTime) {
			string date=apiPracticeTime.FormatDate(dateTimeSet);
			if(isSelf) {
				if(!hasPin) {
					return "You have no PIN for the shared devices yet.";
				}
				return date=="" ? "You have a PIN for the shared devices." : "You have a PIN for the shared devices, set on "+date+".";
			}
			if(!hasPin) {
				return name+" has no PIN for the shared devices yet.";
			}
			return date=="" ? name+" has a PIN for the shared devices." : name+" has a PIN for the shared devices, set on "+date+".";
		}

		///<summary>The settings grid's value cell: a user's name for a user field (marked when hidden), On or Off, or the row's text.</summary>
		public static string GetSettingValue(ApiSettingRow apiSettingRow,IEnumerable<FrontDeskChoice> listUsers) {
			switch(apiSettingRow.Kind) {
				case ApiSettingKind.Boolean:
					return apiSettingRow.ValueText=="true" ? "On" : apiSettingRow.ValueText=="false" ? "Off" : "";
				case ApiSettingKind.User:
					if(apiSettingRow.ValueText=="") {
						return "None";
					}
					FrontDeskChoice? frontDeskChoice=listUsers.FirstOrDefault(x => x.Num.ToString(CultureInfo.InvariantCulture)==apiSettingRow.ValueText);
					if(frontDeskChoice==null) {
						return "User "+apiSettingRow.ValueText;
					}
					return frontDeskChoice.IsHidden ? frontDeskChoice.Name+" (hidden)" : frontDeskChoice.Name;
				case ApiSettingKind.Duration:
					return apiSettingRow.ValueText=="" ? "" : apiSettingRow.ValueText+" (h:mm:ss)";
				default:
					return apiSettingRow.ValueText;
			}
		}
	}

	///<summary>The front desk settings keep the fields this build does not know (a newer server), so they are shown, read-only (3.8). They are never
	///sent: a save sends only the changed fields the field table has.</summary>
	public partial class FrontdeskSettings {
		[JsonExtensionData]
		public Dictionary<string,JsonElement>? ExtensionData { get; set; }
	}
}
