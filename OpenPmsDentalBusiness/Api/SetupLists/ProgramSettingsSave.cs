// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, sections 3.14 and 5.5): the program's own settings (forksetting) and Database Maintenance's checks of the
// setup lists, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>ForkSettings' two writers once routed, and the fixes of the checks whose tables the API writes.</summary>
	public static class ProgramSettingsSave {
		///<summary>A user's own settings, whose key in forksetting ends with the user's number.</summary>
		private static readonly string[] _arrayOwnSettings=new[] { "DictationHoldToTalk","DictationShowFirst","DictationTemplate" };

		///<summary>updateProgramSettings: returns the keys whose value changed. funcGetValueRead: the value this computer has read, null for none; the
		///API refuses when it is another one by now, also when there was none and somebody else has set it meanwhile. isKnown false: it was not told, and the API compares nothing. Throws an ApplicationException with the API's words for any refusal, as ForkSettings.Save does for its
		///own. logPrefix: with the record of an import of EHR value sets, what the import did, which begins the API's log line; the API has the words of every other
		///setting's line itself.</summary>
		internal static List<string> Save(List<ForkSetting> listSettings,Func<string,(bool isKnown,string? value)> funcGetValueRead,string logPrefix) {
			System.Text.Json.Nodes.JsonArray jsonArray=new System.Text.Json.Nodes.JsonArray();
			foreach(ForkSetting forkSetting in listSettings) {
				System.Text.Json.Nodes.JsonObject jsonObject=new System.Text.Json.Nodes.JsonObject {
					[nameof(UpdateProgramSettingsRequestItemsItem.SettingKey)]=forkSetting.SettingKey,[nameof(UpdateProgramSettingsRequestItemsItem.SettingValue)]=forkSetting.SettingValue };
				(bool isKnown,string? value)=funcGetValueRead(forkSetting.SettingKey);
				if(isKnown) {
					jsonObject[nameof(UpdateProgramSettingsRequestItemsItem.ValueOld)]=value;//null says that there was none; left out, the last save would win
				}
				string? logText=forkSetting.SettingKey==EhrValueSetImport.KEY_RELEASE ? ToLogText(logPrefix) : null;
				if(logText!=null) {
					jsonObject[nameof(UpdateProgramSettingsRequestItemsItem.LogText)]=logText;
				}
				jsonArray.Add(jsonObject);
			}
			try {
				return SetupListsApi.GetSession().Send<ProgramSettingsChanged>(new ApiCall(ApiOperations.UpdateProgramSettings) {
					Body=new System.Text.Json.Nodes.JsonObject { [nameof(UpdateProgramSettingsRequest.Items)]=jsonArray } }).Value!.Changed;
			}
			catch(ApiException ex) {
				throw new ApplicationException(string.Join("\r\n",new[] { ex.Message }.Concat(ex.FieldErrors.Select(x => x.Message)).Distinct()),ex);
			}
		}

		///<summary>One line of at most 4,000 characters, as the API takes it; null for none.</summary>
		private static string? ToLogText(string text) {
			string line=new string((text??"").Select(x => char.IsControl(x) ? ' ' : x).ToArray()).Trim();
			return line=="" ? null : line.Substring(0,Math.Min(line.Length,4000));
		}

		///<summary>Whether the key is the signed-in user's own setting and is saved through the API. The lease of the predetermination catch-up is not: it is no
		///setting, and has operations of its own (PredetCatchUpLease.CreateForApi).</summary>
		internal static bool IsOwnSetting(string key) {
			return SetupListsApi.IsOn() && GetOwnSetting(key)!=null;
		}

		private static string? GetOwnSetting(string key) {
			string userNum=(Security.CurUser?.UserNum??0).ToString(CultureInfo.InvariantCulture);
			return _arrayOwnSettings.FirstOrDefault(x => key==x+userNum);
		}

		///<summary>updateUserProgramSetting, a compare-and-set: false when the value is not valueOld any more (null: when there is one by now).</summary>
		internal static bool SaveOwn(string key,string? valueOld,string valueNew) {
			ApiRouting.IsRouted(ApiArea.SetupLists);//refuses when the API cannot be used
			try {
				System.Text.Json.Nodes.JsonObject jsonObject=new System.Text.Json.Nodes.JsonObject {
					[nameof(UpdateUserProgramSettingRequest.Setting)]=GetOwnSetting(key),[nameof(UpdateUserProgramSettingRequest.SettingValue)]=valueNew,
					[nameof(UpdateUserProgramSettingRequest.ValueOld)]=valueOld };//null says that there was none
				SetupListsApi.GetSession().Send<ProgramSettingsChanged>(new ApiCall(ApiOperations.UpdateUserProgramSetting) { Body=jsonObject });
				return true;
			}
			catch(ApiException ex) when((ex.Status==409 && !ex.IsRecordBusy) || ex.Status==412) {
				return false;
			}
		}

		///<summary>runProgramLinksMaintenanceCheck: the fix of a check of Database Maintenance, by its method's name. Returns its text, and the API's
		///words when it was refused, as nothing was fixed then.</summary>
		internal static string FixByCheck(string checkName,bool verbose) {
			try {
				string log=SetupListsApi.GetSession().Send<ProgramLinksMaintenanceCheckResult>(new ApiCall(ApiOperations.RunProgramLinksMaintenanceCheck) {
					Body=new RunProgramLinksMaintenanceCheckRequest { Check=checkName,Mode="Fix",Verbose=verbose } }).Value!.Log;
				return log=="" || log.EndsWith("\n",StringComparison.Ordinal) ? log : log+"\r\n";
			}
			catch(ApiException ex) {
				return checkName+": "+ex.Message+"\r\n";
			}
		}
	}
}
