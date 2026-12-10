// API-SET-3 (docs/specs/api-practice-settings.md, section 5): the online scheduling booking rule sets' operations through one session
// (listSchedulingRules, getSchedulingRule, createSchedulingRule, updateSchedulingRule, deleteSchedulingRule), and the saves Setup > Appointments >
// Online Scheduling makes with them: a rule set created, changed (only the fields changed, with If-Match) or deleted (with If-Match). The list
// carries no ETag, so an edit and a delete first read the rule set (getSchedulingRule, its ETag) and refuse as a 412 when the one read is newer than
// the one listed. A 412 is worded for the rule sets: the window reads the list again. SREL-2: the provider's window reads the rule sets that cover a
// provider and saves the provider's defaults in each (ReadPresets, SavePresets). The rule sets are the practice's setup, not patient data; only
// operation names and numbers are logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Scheduling {
	///<summary>The rule sets as read for the window, or why they are not shown (NotServedMessage).</summary>
	public sealed class SchedulingRulesRead {
		public List<SchedulingRule> Rules { get; set; }=new List<SchedulingRule>();
		///<summary>Why the rule sets are not shown ("" when they are).</summary>
		public string NotServedMessage { get; set; }="";

		public bool IsServed {
			get {
				return NotServedMessage=="";
			}
		}

		public static SchedulingRulesRead NotServed(string message) {
			return new SchedulingRulesRead { NotServedMessage=message };
		}
	}

	///<summary>The rule sets' operations for one signed-in session. Synchronous: the windows call it on a background thread. Throws ApiException.
	///</summary>
	public sealed class SchedulingRulesClient {
		public const int PageSize=100;
		///<summary>The most rule sets read; a longer list is cut.</summary>
		public const int MaxRules=1000;
		///<summary>A 412 on a rule set, in staff words.</summary>
		public const string MessageChanged="This rule set was changed on another computer. The list of rule sets is read again to show the change; then make "
			+"yours again.";
		///<summary>The five operations the window needs: the server must list all of them for the rule sets to be shown.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] { ApiOperations.ListSchedulingRules.OperationId,
			ApiOperations.GetSchedulingRule.OperationId,ApiOperations.CreateSchedulingRule.OperationId,ApiOperations.UpdateSchedulingRule.OperationId,
			ApiOperations.DeleteSchedulingRule.OperationId });
		private readonly Func<ApiSession> _funcSession;

		///<summary>funcSession: ApiConnection.GetSession in the program, a test's session in the tests. address: the API's, for messages.</summary>
		public SchedulingRulesClient(Func<ApiSession> funcSession,string address) {
			_funcSession=funcSession;
			Address=address;
		}

		public string Address { get; }

		///<summary>The API could not be reached (ApiUnavailableException), in staff words, shown in place of the list.</summary>
		public static string GetNotAnsweringMessage(string address) {
			return "The OpenPMS API at "+address+" is not answering, so the rule sets cannot be shown. Click Reload to try again.";
		}

		///<summary>"" when the capabilities let the rule sets be shown, else why not, in staff words.</summary>
		public static string GetNotServedMessage(SystemCapabilities systemCapabilities,string address) {
			string where="The OpenPMS API at "+address;
			//A part turned off lists its operations as not served; it is said as turned off.
			string namePart=ApiSettingsParts.GetCapabilitiesPart(ApiSettingsParts.Scheduling);
			if(systemCapabilities.Parts.Any(x => x.Name==namePart && x.Enabled==false)) {
				return where+" has the scheduling part turned off, so nobody books online.";
			}
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) || !ApiRouting.IsServed(systemCapabilities,OperationIds)) {
				return where+" does not offer the online scheduling rule sets this version of Open PMS edits.";
			}
			return "";
		}

		///<summary>The window's read: the capabilities, then (when served) every rule set by name. Throws ApiException when the API cannot be reached.
		///</summary>
		public SchedulingRulesRead Read() {
			SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			string message=GetNotServedMessage(systemCapabilities,Address);
			if(message!="") {
				return SchedulingRulesRead.NotServed(message);
			}
			return new SchedulingRulesRead { Rules=List() };
		}

		///<summary>Every rule set, page by page, at most MaxRules, by name (SchedulingRuleLogic.Sort).</summary>
		public List<SchedulingRule> List() {
			List<SchedulingRule> listRules=new List<SchedulingRule>();
			for(int offset=0;offset<MaxRules;offset+=PageSize) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Limit",PageSize.ToString(CultureInfo.InvariantCulture)),
				};
				SchedulingRuleList schedulingRuleList=_funcSession().Send<SchedulingRuleList>(new ApiCall(ApiOperations.ListSchedulingRules) { Query=listQuery }).Value!;
				listRules.AddRange(schedulingRuleList.Items.Where(x => x!=null));
				if(schedulingRuleList.Items.Count<PageSize || string.IsNullOrEmpty(schedulingRuleList.Next)) {
					break;
				}
			}
			return SchedulingRuleLogic.Sort(listRules.GroupBy(x => x.RuleNum).Select(x => x.First()).Take(MaxRules));
		}

		///<summary>One rule set with its ETag (getSchedulingRule).</summary>
		public ApiResponse<SchedulingRule> Get(long ruleNum) {
			return _funcSession().Send<SchedulingRule>(new ApiCall(ApiOperations.GetSchedulingRule) {
				PathValues=new Dictionary<string,long> { { "RuleNum",ruleNum } },
			});
		}

		///<summary>The rule set as the API has it now, with its ETag; a 412 (MessageChanged) when it changed since schedulingRuleListed was read.</summary>
		public ApiResponse<SchedulingRule> GetFresh(SchedulingRule schedulingRuleListed) {
			ApiResponse<SchedulingRule> apiResponse=Get(schedulingRuleListed.RuleNum);
			SchedulingRule schedulingRule=apiResponse.Value!;
			if(schedulingRuleListed.DateTStamp!=null && schedulingRule.DateTStamp!=null && schedulingRule.DateTStamp!=schedulingRuleListed.DateTStamp) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.GetSchedulingRule.OperationId,"changed","",MessageChanged);
			}
			return apiResponse;
		}

		///<summary>Makes a rule set (createSchedulingRule). idempotencyKey: one per click of OK, so a retry replays the first answer.</summary>
		public SchedulingRule Create(SchedulingRuleCreate schedulingRuleCreate,string idempotencyKey) {
			return _funcSession().Send<SchedulingRule>(new ApiCall(ApiOperations.CreateSchedulingRule) {
				IdempotencyKey=idempotencyKey,
				Body=schedulingRuleCreate,
			}).Value!;
		}

		///<summary>Changes a rule set (updateSchedulingRule with If-Match): the fields in jsonObjectChanges only (SchedulingRuleLogic.ToUpdate). A 412 says
		///MessageChanged.</summary>
		public ApiResponse<SchedulingRule> Update(long ruleNum,string eTag,JsonObject jsonObjectChanges) {
			if(string.IsNullOrEmpty(eTag)) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.UpdateSchedulingRule.OperationId,"not_read","",MessageChanged);
			}
			try {
				return _funcSession().Send<SchedulingRule>(new ApiCall(ApiOperations.UpdateSchedulingRule) {
					PathValues=new Dictionary<string,long> { { "RuleNum",ruleNum } },
					IfMatch=eTag,
					Body=jsonObjectChanges,
				});
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,MessageChanged);
			}
		}

		///<summary>Deletes a rule set (deleteSchedulingRule with If-Match). A 412 says MessageChanged.</summary>
		public void Delete(long ruleNum,string eTag) {
			if(string.IsNullOrEmpty(eTag)) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.DeleteSchedulingRule.OperationId,"not_read","",MessageChanged);
			}
			try {
				_funcSession().Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteSchedulingRule) {
					PathValues=new Dictionary<string,long> { { "RuleNum",ruleNum } },
					IfMatch=eTag,
				});
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,MessageChanged);
			}
		}

		#region The window's saves
		///<summary>The rule set window's OK: a new rule set (schedulingRuleOld null), or the changes to schedulingRuleOld (as read with eTag) sent. Returns
		///the rule set as the API has it (schedulingRuleOld when nothing changed). Throws ArgumentException when the draft does not pass
		///SchedulingRuleLogic.Check.</summary>
		public SchedulingRule Save(SchedulingRuleDraft schedulingRuleDraft,SchedulingRuleChoices schedulingRuleChoices,SchedulingRule? schedulingRuleOld,
			string eTag,string idempotencyKey)
		{
			if(schedulingRuleOld==null) {
				return Create(SchedulingRuleLogic.ToCreate(schedulingRuleDraft,schedulingRuleChoices),idempotencyKey);
			}
			JsonObject? jsonObjectChanges=SchedulingRuleLogic.ToUpdate(schedulingRuleDraft,schedulingRuleChoices,schedulingRuleOld);
			if(jsonObjectChanges==null) {
				return schedulingRuleOld;
			}
			return Update(schedulingRuleOld.RuleNum,eTag,jsonObjectChanges).Value!;
		}

		///<summary>Delete in the list: the rule set as listed, read again for its ETag (412 when it changed meanwhile), then deleted.</summary>
		public void DeleteListed(SchedulingRule schedulingRuleListed) {
			ApiResponse<SchedulingRule> apiResponse=GetFresh(schedulingRuleListed);
			Delete(schedulingRuleListed.RuleNum,apiResponse.ETag);
		}
		#endregion The window's saves

		#region A provider's defaults (SREL-2)
		///<summary>The provider's window: the capabilities, then (when served) each rule set that covers the provider (SchedulingReleaseRulesLogic
		///.CoversProvider), read again for its ETag, with the provider's defaults in it. Throws ApiException when the API cannot be reached.</summary>
		public SchedulingPresetsRead ReadPresets(long provNum,bool hasClinics,IReadOnlyCollection<long> listClinicNumsProv) {
			SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			string message=GetNotServedMessage(systemCapabilities,Address);
			if(message!="") {
				return SchedulingPresetsRead.NotServed(message);
			}
			SchedulingPresetsRead schedulingPresetsRead=new SchedulingPresetsRead();
			foreach(SchedulingRule schedulingRuleListed in SchedulingReleaseRulesLogic.GetRulesForProvider(List(),hasClinics,listClinicNumsProv)) {
				ApiResponse<SchedulingRule> apiResponse=Get(schedulingRuleListed.RuleNum);
				schedulingPresetsRead.Rows.Add(SchedulingReleaseRulesLogic.ToRow(apiResponse.Value!,apiResponse.ETag,provNum));
			}
			return schedulingPresetsRead;
		}

		///<summary>The provider's window's Save (SREL-3: one set, owner 2026-12-09): the set is written into every row whose rule set does not hold it yet
		///(SchedulingReleaseRulesLogic.ForRule: the chosen operatories it offers; the whole Releases part with that rule set's If-Match), in order. A refusal
		///in one rule set does not stop the others: a row saved takes the rule set as the API answered it and its Problem is cleared; a 412 reads that rule
		///set again (the set typed is kept, so the next Save writes it there); a 409, 422 or 403 keeps the row as it was; the API not answering marks that
		///row and the ones after it that still differ, and stops. Each row not saved gets its Problem, so the next Save sends only what still differs. Throws
		///ArgumentException when the set does not pass SchedulingReleaseRulesLogic.CheckPreset (the window checks first).</summary>
		public SchedulingPresetSaveResult SavePresets(List<SchedulingPresetRow> listRows,SchedulingPresetDraft schedulingPresetDraftShared,long provNum) {
			SchedulingPresetSaveResult schedulingPresetSaveResult=new SchedulingPresetSaveResult();
			List<string> listProblems=new List<string>();
			bool isUnreachable=false;
			for(int i=0;i<listRows.Count;i++) {
				SchedulingPresetRow schedulingPresetRow=listRows[i];
				JsonObject? jsonObjectChanges=SchedulingReleaseRulesLogic.ToPresetUpdate(SchedulingReleaseRulesLogic.ForRule(schedulingPresetDraftShared,schedulingPresetRow),
					schedulingPresetRow.Rule,provNum);
				if(jsonObjectChanges==null) {
					schedulingPresetRow.Problem="";
					continue;
				}
				if(isUnreachable) {
					schedulingPresetRow.Problem=SchedulingReleaseRulesLogic.MessagePresetNotReached;
				}
				else {
					schedulingPresetRow.Problem=SaveOnePreset(schedulingPresetRow,jsonObjectChanges,provNum,schedulingPresetSaveResult,out isUnreachable);
				}
				if(schedulingPresetRow.Problem=="") {
					schedulingPresetSaveResult.CountSaved++;
					continue;
				}
				schedulingPresetSaveResult.ListNotSaved.Add(schedulingPresetRow.Rule.Name);
				listProblems.Add("Rule set "+schedulingPresetRow.Rule.Name+": "+schedulingPresetRow.Problem);
			}
			schedulingPresetSaveResult.Problem=string.Join("\r\n",listProblems);
			return schedulingPresetSaveResult;
		}

		///<summary>Writes the provider's defaults into one rule set; "" when saved (the row takes the rule set as answered), else why not. isUnreachable:
		///the API did not answer, so the rows after it are not tried.</summary>
		private string SaveOnePreset(SchedulingPresetRow schedulingPresetRow,JsonObject jsonObjectChanges,long provNum,
			SchedulingPresetSaveResult schedulingPresetSaveResult,out bool isUnreachable)
		{
			isUnreachable=false;
			string ruleNum=schedulingPresetRow.Rule.RuleNum.ToString(CultureInfo.InvariantCulture);
			try {
				ApiResponse<SchedulingRule> apiResponse=Update(schedulingPresetRow.Rule.RuleNum,schedulingPresetRow.ETag,jsonObjectChanges);
				SetRow(schedulingPresetRow,apiResponse,provNum);
				return "";
			}
			catch(ApiPreconditionFailedException ex) {
				ApiLog.Write("A provider's online scheduling defaults were not saved (rule set "+ruleNum+"): "+ex.ToLogLine());
				schedulingPresetSaveResult.IsChangedElsewhere=true;
				try {
					SetRow(schedulingPresetRow,Get(schedulingPresetRow.Rule.RuleNum),provNum);
				}
				catch(ApiUnavailableException exAgain) {
					ApiLog.Write("A rule set could not be read again (rule set "+ruleNum+"): "+exAgain.ToLogLine());
					isUnreachable=true;
				}
				catch(ApiException exAgain) {
					ApiLog.Write("A rule set could not be read again (rule set "+ruleNum+"): "+exAgain.ToLogLine());
				}
				return SchedulingReleaseRulesLogic.MessagePresetChanged;
			}
			catch(ApiUnavailableException ex) {
				ApiLog.Write("A provider's online scheduling defaults were not saved (rule set "+ruleNum+"): "+ex.ToLogLine());
				isUnreachable=true;
				return SchedulingReleaseRulesLogic.MessagePresetNotReached;
			}
			catch(ApiException ex) {
				ApiLog.Write("A provider's online scheduling defaults were not saved (rule set "+ruleNum+"): "+ex.ToLogLine());
				return SchedulingReleaseRulesLogic.GetPresetRefusal(ex);
			}
		}

		private static void SetRow(SchedulingPresetRow schedulingPresetRow,ApiResponse<SchedulingRule> apiResponse,long provNum) {
			List<long>? listOffered=schedulingPresetRow.OperatoryNumsOffered;
			schedulingPresetRow.Rule=apiResponse.Value!;
			schedulingPresetRow.ETag=apiResponse.ETag;
			schedulingPresetRow.Draft=SchedulingReleaseRulesLogic.FromPreset(SchedulingReleaseRulesLogic.GetPreset(apiResponse.Value!,provNum));
			if(listOffered!=null) {
				schedulingPresetRow.OperatoryNumsOffered=listOffered.Concat(schedulingPresetRow.Draft.OperatoryNums).Distinct().ToList();
			}
		}
		#endregion A provider's defaults (SREL-2)
	}
}
