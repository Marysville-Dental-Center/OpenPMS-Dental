// API-SET-1 (docs/specs/api-practice-settings.md, section 3): the OpenPMS API's settings catalog. getSettingsCatalog lists every behaviour value of a
// part (a Setting staff change, a Derived value read from the program's own setup, or a Constant); getSettingValues reads a part's Setting values
// with an ETag; updateSettingValues sends only the keys changed, with If-Match (412 when the part changed meanwhile; 422 for a key or value the API
// refuses, each key in the problem's errors). A part's settings are served when the capabilities list the three operations, the part is not turned
// off, and the catalog has an entry of the part to show. Also the speech review assistants' own list (listSpeechReviewAssistants,
// setSpeechReviewAssistants). The program keeps no copy: each window reads them when it opens and saves them back.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The catalog's parts (SystemSettingsPart) the program has screens for, and how each reads in a sentence.</summary>
	public static class ApiSettingsParts {
		public const string Comm="Comm";
		public const string Forms="Forms";
		public const string Frontdesk="Frontdesk";
		public const string Maintenance="Maintenance";
		public const string PatientMe="PatientMe";
		public const string Scheduling="Scheduling";
		public const string Speech="Speech";
		public const string Workflow="Workflow";

		///<summary>The part as staff read it in a sentence ("the patient app settings").</summary>
		public static string GetText(string part) {
			switch(part) {
				case Comm: return "communication";
				case Forms: return "forms";
				case Frontdesk: return "front desk";
				case Maintenance: return "maintenance";
				case PatientMe: return "patient app";
				case Scheduling: return "online scheduling";
				case Speech: return "speech";
				case Workflow: return "workflow";
			}
			return "practice";
		}

		///<summary>The capabilities' part (SystemPart.Name) that serves the part's work, whose Enabled false turns the settings off too; "" when the
		///capabilities name no part for it (maintenance, speech).</summary>
		public static string GetCapabilitiesPart(string part) {
			switch(part) {
				case Comm: return "comm";
				case Forms: return "forms";
				case Frontdesk: return "frontdesk";
				case PatientMe: return "patient";
				case Scheduling: return "scheduling";
				case Workflow: return "workflow";
			}
			return "";
		}
	}

	///<summary>One part's settings as read: its catalog entries, the Setting values with their ETag, when they last changed; or why the part is not shown
	///(NotServedMessage).</summary>
	public sealed class ApiSettingsSection {
		public string Part { get; set; }="";
		public List<SystemSetting> Entries { get; set; }=new List<SystemSetting>();
		public JsonObject Values { get; set; }=new JsonObject();
		public string ETag { get; set; }="";
		public DateTimeOffset? DateTimeModified { get; set; }
		///<summary>Why the part's settings are not shown ("" when they are).</summary>
		public string NotServedMessage { get; set; }="";

		public bool IsServed {
			get {
				return NotServedMessage=="";
			}
		}

		public static ApiSettingsSection NotServed(string part,string message) {
			return new ApiSettingsSection { Part=part,NotServedMessage=message };
		}
	}

	///<summary>The catalog's operations for one signed-in session. Synchronous: the windows call it on a background thread. Throws ApiException.</summary>
	public sealed class ApiSettingsClient {
		///<summary>The resource a part's values' ETag is kept under.</summary>
		public static string GetValuesResource(string part) {
			return "/settings/values?Part="+part;
		}

		public const string ReviewAssistantsResource="/speech/reviewassistants";
		///<summary>The three operations of the catalog: the server must list all of them for any part's settings to be shown.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] { ApiOperations.GetSettingsCatalog.OperationId,
			ApiOperations.GetSettingValues.OperationId,ApiOperations.UpdateSettingValues.OperationId });
		///<summary>The most entries of a part shown; a longer catalog is cut.</summary>
		public const int MaxEntries=500;
		private readonly Func<ApiSession> _funcSession;
		private readonly ApiETags _apiETags;

		public ApiSettingsClient(Func<ApiSession> funcSession,ApiETags apiETags) {
			_funcSession=funcSession;
			_apiETags=apiETags;
		}

		///<summary>Whether the server serves the settings catalog (the three operations, in parts that are not turned off).</summary>
		public static bool IsCatalogServed(SystemCapabilities systemCapabilities) {
			return ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) && ApiRouting.IsServed(systemCapabilities,OperationIds);
		}

		///<summary>"" when the capabilities let the part's settings be shown, else why not, in staff words (address: the API's, for the message).</summary>
		public static string GetNotServedMessage(SystemCapabilities systemCapabilities,string part,string address) {
			string where="The OpenPMS API at "+address;
			if(!IsCatalogServed(systemCapabilities)) {
				return where+" does not offer the practice settings this version of Open PMS edits.";
			}
			string namePart=ApiSettingsParts.GetCapabilitiesPart(part);
			if(namePart!="" && systemCapabilities.Parts.Any(x => x.Name==namePart && x.Enabled==false)) {
				return where+" has the "+ApiSettingsParts.GetText(part)+" part turned off.";
			}
			return "";
		}

		///<summary>The part's catalog entries, as the API orders them (by group, then Order), at most MaxEntries.</summary>
		public List<SystemSetting> GetCatalog(string part) {
			ApiResponse<SystemSettingList> apiResponse=_funcSession().Send<SystemSettingList>(new ApiCall(ApiOperations.GetSettingsCatalog) {
				Query=new[] { new KeyValuePair<string,string>("Part",part) } });
			//The catalog has no paging parameters: Next is always null. Entries of another part (none expected) are left out.
			return apiResponse.Value!.Items.Where(x => x!=null && x.Part==part).Take(MaxEntries).ToList();
		}

		///<summary>The part's Setting values with their ETag (kept for the save).</summary>
		public ApiSettingsSection GetValues(string part) {
			ApiResponse<SystemSettingValues> apiResponse=_funcSession().Send<SystemSettingValues>(new ApiCall(ApiOperations.GetSettingValues) {
				Query=new[] { new KeyValuePair<string,string>("Part",part) } });
			Remember(part,apiResponse.ETag);
			return ToSection(part,apiResponse);
		}

		///<summary>The part's catalog and values: the values only when the catalog has a Setting entry of the part (Derived entries carry their own).
		///</summary>
		public ApiSettingsSection ReadSection(string part) {
			List<SystemSetting> listEntries=GetCatalog(part);
			ApiSettingsSection apiSettingsSection;
			if(listEntries.Any(x => x.Kind=="Setting")) {
				apiSettingsSection=GetValues(part);
			}
			else {
				apiSettingsSection=new ApiSettingsSection { Part=part };
			}
			apiSettingsSection.Entries=listEntries;
			return apiSettingsSection;
		}

		///<summary>Saves jsonObjectChanges (only the keys changed; null sets a value back to none) with eTag, the part's as the window read it. A 412 is
		///worded for the settings ("Reload them"); a 403 names the permission; a 422 carries the keys refused (ApiSettingsEditor.GetSaveProblem). Returns
		///the part's values as saved, with their new ETag, and the entries given.</summary>
		public ApiSettingsSection SaveValues(string part,JsonObject jsonObjectChanges,string eTag,List<SystemSetting> listEntries) {
			if(jsonObjectChanges.Count==0) {
				throw new ArgumentException("Nothing to change.",nameof(jsonObjectChanges));
			}
			if(string.IsNullOrEmpty(eTag)) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.UpdateSettingValues.OperationId,"not_read","",MessageChanged);
			}
			JsonObject jsonObjectBody=new JsonObject { ["Values"]=jsonObjectChanges.DeepClone() };
			ApiResponse<SystemSettingValues> apiResponse;
			try {
				apiResponse=_funcSession().Send<SystemSettingValues>(new ApiCall(ApiOperations.UpdateSettingValues) {
					Query=new[] { new KeyValuePair<string,string>("Part",part) },Body=jsonObjectBody,IfMatch=eTag });
			}
			catch(ApiPreconditionFailedException ex) {
				_apiETags.Forget(GetValuesResource(part));
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,MessageChanged);
			}
			Remember(part,apiResponse.ETag);
			ApiSettingsSection apiSettingsSection=ToSection(part,apiResponse);
			apiSettingsSection.Entries=listEntries;
			return apiSettingsSection;
		}

		///<summary>412 on a settings save, in staff words.</summary>
		public const string MessageChanged="These settings were changed on another computer since they were opened. Reload them to see the change, then "
			+"make yours again.";

		private void Remember(string part,string eTag) {
			if(eTag=="") {
				_apiETags.Forget(GetValuesResource(part));
			}
			else {
				_apiETags.Remember(GetValuesResource(part),eTag);
			}
		}

		private static ApiSettingsSection ToSection(string part,ApiResponse<SystemSettingValues> apiResponse) {
			SystemSettingValues systemSettingValues=apiResponse.Value!;
			JsonObject jsonObjectValues=systemSettingValues.Values.ValueKind==JsonValueKind.Object
				? (JsonObject)JsonNode.Parse(systemSettingValues.Values.GetRawText())!
				: new JsonObject();
			return new ApiSettingsSection { Part=part,Values=jsonObjectValues,ETag=apiResponse.ETag,DateTimeModified=systemSettingValues.DateTimeModified };
		}

		///<summary>Reads a part's section for a window: the capabilities, then (when served) the catalog and the values. A part not served, or with no
		///entry to show, comes back with its NotServedMessage. Throws ApiException when the API cannot be reached.</summary>
		public static ApiSettingsSection Read(Func<ApiSession> funcSession,ApiETags apiETags,string part,string address) {
			SystemCapabilities systemCapabilities=funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			string message=GetNotServedMessage(systemCapabilities,part,address);
			if(message!="") {
				return ApiSettingsSection.NotServed(part,message);
			}
			ApiSettingsSection apiSettingsSection=new ApiSettingsClient(funcSession,apiETags).ReadSection(part);
			if(!apiSettingsSection.Entries.Any(x => x.Kind!="Constant")) {
				return ApiSettingsSection.NotServed(part,"The OpenPMS API at "+address+" has no "+ApiSettingsParts.GetText(part)+" settings to change.");
			}
			return apiSettingsSection;
		}

		#region Speech review assistants
		///<summary>Which users may review which providers' speech jobs, with the list's ETag (kept for SetReviewAssistants).</summary>
		public List<SpeechReviewAssistant> ListReviewAssistants(out string eTag) {
			ApiResponse<SpeechReviewAssistantList> apiResponse=_funcSession().Send<SpeechReviewAssistantList>(new ApiCall(ApiOperations.ListSpeechReviewAssistants));
			eTag=apiResponse.ETag;
			if(eTag!="") {
				_apiETags.Remember(ReviewAssistantsResource,eTag);
			}
			return apiResponse.Value!.Items.ToList();
		}

		///<summary>Replaces the whole list (a user once; the API checks that users and providers exist, 422) with eTag as read; a 412 is worded for the
		///list. Returns the list as saved and its new ETag.</summary>
		public List<SpeechReviewAssistant> SetReviewAssistants(List<SpeechReviewAssistant> listAssistants,string eTag,out string eTagNew) {
			if(listAssistants.GroupBy(x => x.UserNum).Any(x => x.Count()>1)) {
				throw new ArgumentException("A user is listed twice.",nameof(listAssistants));
			}
			if(string.IsNullOrEmpty(eTag)) {
				throw new ApiPreconditionFailedException(ApiOperations.SetSpeechReviewAssistants.OperationId,"not_read","","list of review assistants");
			}
			SpeechReviewAssistantsUpdate speechReviewAssistantsUpdate=new SpeechReviewAssistantsUpdate {
				Items=listAssistants.Select(x => new SpeechReviewAssistant { UserNum=x.UserNum,ProvNums=x.ProvNums.Distinct().ToList() }).ToList() };
			ApiResponse<SpeechReviewAssistantList> apiResponse;
			try {
				apiResponse=_funcSession().Send<SpeechReviewAssistantList>(new ApiCall(ApiOperations.SetSpeechReviewAssistants) {
					Body=speechReviewAssistantsUpdate,IfMatch=eTag });
			}
			catch(ApiPreconditionFailedException ex) {
				_apiETags.Forget(ReviewAssistantsResource);
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,"list of review assistants");
			}
			eTagNew=apiResponse.ETag;
			if(eTagNew=="") {
				_apiETags.Forget(ReviewAssistantsResource);
			}
			else {
				_apiETags.Remember(ReviewAssistantsResource,eTagNew);
			}
			return apiResponse.Value!.Items.ToList();
		}
		#endregion Speech review assistants
	}
}
