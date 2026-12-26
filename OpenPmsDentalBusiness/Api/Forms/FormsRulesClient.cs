// API-SET-2 (docs/specs/api-practice-settings.md, section 5): the forms due rules' operations through one session (listFormsRules, getFormsRule,
// createFormsRule, updateFormsRule, deleteFormsRule), and the saves Setup > Forms and Notes > eForms' Due Rules tab makes with them: a rule created or changed (only
// the fields changed, with If-Match), a rule deleted, a rule moved up or down (the ItemOrder of the rules it passes). The list carries no ETag, so a
// change first reads the rule (getFormsRule, its ETag) and refuses as a 412 when the rule read is newer than the rule listed. A 412 is worded for the
// due rules: the window reads the list again. The rules are the practice's setup, not patient data; only operation names and numbers are logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Forms {
	///<summary>The due rules as read for the window, or why they are not shown (NotServedMessage).</summary>
	public sealed class FormsRulesRead {
		public List<FormsRule> Rules { get; set; }=new List<FormsRule>();
		///<summary>Why the due rules are not shown ("" when they are).</summary>
		public string NotServedMessage { get; set; }="";

		public bool IsServed {
			get {
				return NotServedMessage=="";
			}
		}

		public static FormsRulesRead NotServed(string message) {
			return new FormsRulesRead { NotServedMessage=message };
		}
	}

	///<summary>The due rules' operations for one signed-in session. Synchronous: the windows call it on a background thread. Throws ApiException.</summary>
	public sealed class FormsRulesClient {
		public const int PageSize=100;
		///<summary>The most rules read; a longer list is cut.</summary>
		public const int MaxRules=1000;
		///<summary>A 412 on a due rule, in staff words.</summary>
		public const string MessageChanged="This due rule was changed on another computer. The list of due rules is read again to show the change; then make "
			+"yours again.";
		///<summary>The five operations the Due Rules tab needs: the server must list all of them for the tab to be shown.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] { ApiOperations.ListFormsRules.OperationId,
			ApiOperations.GetFormsRule.OperationId,ApiOperations.CreateFormsRule.OperationId,ApiOperations.UpdateFormsRule.OperationId,
			ApiOperations.DeleteFormsRule.OperationId });
		private readonly Func<ApiSession> _funcSession;

		///<summary>funcSession: ApiConnection.GetSession in the program, a test's session in the tests. address: the API's, for messages.</summary>
		public FormsRulesClient(Func<ApiSession> funcSession,string address) {
			_funcSession=funcSession;
			Address=address;
		}

		public string Address { get; }

		///<summary>"" when the capabilities let the due rules be shown, else why not, in staff words.</summary>
		public static string GetNotServedMessage(SystemCapabilities systemCapabilities,string address) {
			string where="The OpenPMS API at "+address;
			//A part turned off lists its operations as not served; it is said as turned off.
			string namePart=ApiSettingsParts.GetCapabilitiesPart(ApiSettingsParts.Forms);
			if(systemCapabilities.Parts.Any(x => x.Name==namePart && x.Enabled==false)) {
				return where+" has the forms part turned off, so no form is due by a rule.";
			}
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) || !ApiRouting.IsServed(systemCapabilities,OperationIds)) {
				return where+" does not offer the forms' due rules this version of Open PMS edits. The other tabs work as before.";
			}
			return "";
		}

		///<summary>The window's read: the capabilities, then (when served) every rule in order. Throws ApiException when the API cannot be reached.</summary>
		public FormsRulesRead Read() {
			SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			string message=GetNotServedMessage(systemCapabilities,Address);
			if(message!="") {
				return FormsRulesRead.NotServed(message);
			}
			return new FormsRulesRead { Rules=List() };
		}

		///<summary>Every rule, page by page, at most MaxRules, in their order (FormsRuleLogic.Sort).</summary>
		public List<FormsRule> List() {
			List<FormsRule> listRules=new List<FormsRule>();
			for(int offset=0;offset<MaxRules;offset+=PageSize) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Limit",PageSize.ToString(CultureInfo.InvariantCulture)),
				};
				FormsRuleList formsRuleList=_funcSession().Send<FormsRuleList>(new ApiCall(ApiOperations.ListFormsRules) { Query=listQuery }).Value!;
				listRules.AddRange(formsRuleList.Items.Where(x => x!=null));
				if(formsRuleList.Items.Count<PageSize || string.IsNullOrEmpty(formsRuleList.Next)) {
					break;
				}
			}
			return FormsRuleLogic.Sort(listRules.GroupBy(x => x.RuleNum).Select(x => x.First()).Take(MaxRules));
		}

		///<summary>One rule with its ETag (getFormsRule).</summary>
		public ApiResponse<FormsRule> Get(long ruleNum) {
			return _funcSession().Send<FormsRule>(new ApiCall(ApiOperations.GetFormsRule) {
				PathValues=new Dictionary<string,long> { { "RuleNum",ruleNum } },
			});
		}

		///<summary>The rule as the API has it now, with its ETag; a 412 (MessageChanged) when it changed since formsRuleListed was read.</summary>
		public ApiResponse<FormsRule> GetFresh(FormsRule formsRuleListed) {
			ApiResponse<FormsRule> apiResponse=Get(formsRuleListed.RuleNum);
			FormsRule formsRule=apiResponse.Value!;
			if(formsRuleListed.DateTStamp!=null && formsRule.DateTStamp!=null && formsRule.DateTStamp!=formsRuleListed.DateTStamp) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.GetFormsRule.OperationId,"changed","",MessageChanged);
			}
			return apiResponse;
		}

		///<summary>Makes a rule (createFormsRule). idempotencyKey: one per click of OK, so a retry replays the first answer.</summary>
		public FormsRule Create(FormsRuleCreate formsRuleCreate,string idempotencyKey) {
			return _funcSession().Send<FormsRule>(new ApiCall(ApiOperations.CreateFormsRule) {
				IdempotencyKey=idempotencyKey,
				Body=formsRuleCreate,
			}).Value!;
		}

		///<summary>Changes a rule (updateFormsRule with If-Match): only the fields set, and listNullFields sent as null. A 412 says MessageChanged.</summary>
		public ApiResponse<FormsRule> Update(long ruleNum,string eTag,FormsRuleUpdate formsRuleUpdate,IReadOnlyCollection<string>? listNullFields=null) {
			if(string.IsNullOrEmpty(eTag)) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.UpdateFormsRule.OperationId,"not_read","",MessageChanged);
			}
			try {
				return _funcSession().Send<FormsRule>(new ApiCall(ApiOperations.UpdateFormsRule) {
					PathValues=new Dictionary<string,long> { { "RuleNum",ruleNum } },
					IfMatch=eTag,
					Body=formsRuleUpdate,
					NullFields=listNullFields!=null && listNullFields.Count>0 ? listNullFields : null,
				});
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,MessageChanged);
			}
		}

		///<summary>Deletes a rule (deleteFormsRule with If-Match). A 412 says MessageChanged.</summary>
		public void Delete(long ruleNum,string eTag) {
			if(string.IsNullOrEmpty(eTag)) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.DeleteFormsRule.OperationId,"not_read","",MessageChanged);
			}
			try {
				_funcSession().Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteFormsRule) {
					PathValues=new Dictionary<string,long> { { "RuleNum",ruleNum } },
					IfMatch=eTag,
				});
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,MessageChanged);
			}
		}

		#region The tab's saves
		///<summary>Edit Due Rule's OK: a new rule (formsRuleOld null) made at itemOrderNew, or the changes to formsRuleOld (as read with eTag) sent. Returns
		///the rule as the API has it (formsRuleOld when nothing changed). Throws ArgumentException when the draft does not pass FormsRuleLogic.Check.</summary>
		public FormsRule Save(FormsRuleDraft formsRuleDraft,FormsRuleChoices formsRuleChoices,FormsRule? formsRuleOld,string eTag,int itemOrderNew,
			string idempotencyKey)
		{
			if(formsRuleOld==null) {
				return Create(FormsRuleLogic.ToCreate(formsRuleDraft,formsRuleChoices,itemOrderNew),idempotencyKey);
			}
			FormsRuleUpdate? formsRuleUpdate=FormsRuleLogic.ToUpdate(formsRuleDraft,formsRuleChoices,formsRuleOld,out List<string> listNullFields);
			if(formsRuleUpdate==null && listNullFields.Count==0) {
				return formsRuleOld;
			}
			return Update(formsRuleOld.RuleNum,eTag,formsRuleUpdate??new FormsRuleUpdate(),listNullFields).Value!;
		}

		///<summary>Delete on the tab: the rule as listed, read again for its ETag (412 when it changed meanwhile), then deleted.</summary>
		public void DeleteListed(FormsRule formsRuleListed) {
			ApiResponse<FormsRule> apiResponse=GetFresh(formsRuleListed);
			Delete(formsRuleListed.RuleNum,apiResponse.ETag);
		}

		///<summary>Up (isUp) or Down on the rule at index of listRulesSorted: each rule whose ItemOrder changes (FormsRuleLogic.GetOrderChanges) read
		///again for its ETag (412 when it changed meanwhile) and sent its new order. Returns how many rules were changed.</summary>
		public int Move(List<FormsRule> listRulesSorted,int index,bool isUp) {
			List<KeyValuePair<long,int>> listChanges=FormsRuleLogic.GetOrderChanges(listRulesSorted,index,isUp);
			//Every rule is read first, so a rule changed elsewhere stops the move before any order is sent.
			List<Tuple<long,string,int>> listToSend=new List<Tuple<long,string,int>>();
			foreach(KeyValuePair<long,int> keyValuePair in listChanges) {
				FormsRule formsRuleListed=listRulesSorted.First(x => x.RuleNum==keyValuePair.Key);
				listToSend.Add(Tuple.Create(keyValuePair.Key,GetFresh(formsRuleListed).ETag,keyValuePair.Value));
			}
			foreach(Tuple<long,string,int> tuple in listToSend) {
				Update(tuple.Item1,tuple.Item2,new FormsRuleUpdate { ItemOrder=tuple.Item3 });
			}
			return listToSend.Count;
		}
		#endregion The tab's saves
	}
}
