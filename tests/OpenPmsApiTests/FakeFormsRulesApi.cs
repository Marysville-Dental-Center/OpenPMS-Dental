// API-SET-2: the fake API's forms due rules (docs/specs/api-practice-settings.md, section 5; the specification's FormsRules operations): list paged by
// Offset and Limit; create (422 for a form that does not exist or code ranges of different lengths, each field in the problem's errors; 409 once when a
// test asks); get with an ETag; update with If-Match (412 when changed elsewhere), only the fields sent, a null clearing one; delete with If-Match;
// PatientServicesSetup on every save (403 for the users a test names). Listed in the capabilities' "forms" part while IsServed. In memory, synthetic
// data only. Served by FakeApiServer for /forms/rules.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Forms;

namespace OpenPmsApi.Tests {
	public sealed class FakeFormsRulesApi {
		private readonly object _lock=new object();
		private long _numLast=200;
		private readonly Dictionary<long,int> _dictVersions=new Dictionary<long,int>();
		private DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,1,9,0,0,TimeSpan.FromHours(-8));
		public List<FormsRule> ListRules { get; }=new List<FormsRule>();
		///<summary>The forms that exist (EFormDefNum to title); a rule naming another is refused (422).</summary>
		public Dictionary<long,string> DictForms { get; }=new Dictionary<long,string> {
			{ 1,"Patient Registration" },{ 2,"Medical History" },{ 3,"Consent for Treatment" },{ 4,"Financial Policy" },{ 5,"Discount Plan Agreement" } };
		///<summary>Whether the capabilities list the five operations (a "forms" part).</summary>
		public bool IsServed { get; set; }=true;
		///<summary>The capabilities' "forms" part's Enabled.</summary>
		public bool IsPartEnabled { get; set; }=true;
		///<summary>Users the API refuses a save to (403): they lack PatientServicesSetup.</summary>
		public HashSet<long> UsersWithoutPermission { get; }=new HashSet<long>();
		///<summary>The next create or update is refused with 409 and this title (once).</summary>
		public string ConflictNext { get; set; }="";
		///<summary>Bodies sent, as "METHOD path" and the JSON.</summary>
		public List<Tuple<string,string>> ListBodies { get; }=new List<Tuple<string,string>>();
		///<summary>Every request's "METHOD path If-Match".</summary>
		public List<string> ListCalls { get; }=new List<string>();

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			if(!IsServed) {
				return;
			}
			SystemPart systemPart=new SystemPart { Name="forms",Enabled=IsPartEnabled };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/forms/rules",Since="1.0",Operations=FormsRulesClient.OperationIds.ToList() });
			systemCapabilities.Parts.Add(systemPart);
		}

		///<summary>Adds a rule as the API holds it, at the end of the order, returning it.</summary>
		public FormsRule Add(long eFormDefNum,string trigger,string frequency,Action<FormsRule>? actionMore=null) {
			lock(_lock) {
				FormsRule formsRule=new FormsRule { RuleNum=++_numLast,EFormDefNum=eFormDefNum,Trigger=trigger,Frequency=frequency,RequiredBeforeVisit=true,
					StaffPresentOnly=false,StoredAs="Api",ItemOrder=ListRules.Count,Description=DictForms.GetValueOrDefault(eFormDefNum,""),
					CodeRanges=new List<FormsCodeRange>(),ExcludeDiscountPlanNums=new List<long>() };
				actionMore?.Invoke(formsRule);
				Stamp(formsRule);
				ListRules.Add(formsRule);
				_dictVersions[formsRule.RuleNum]=1;
				return formsRule;
			}
		}

		///<summary>A save on another computer: the rule's version and time stamp move.</summary>
		public void ChangeElsewhere(long ruleNum) {
			lock(_lock) {
				_dictVersions[ruleNum]++;
				Stamp(ListRules.First(x => x.RuleNum==ruleNum));
			}
		}

		public string GetETag(long ruleNum) {
			lock(_lock) {
				return ETag(ruleNum);
			}
		}

		public FormsRule Get(long ruleNum) {
			lock(_lock) {
				return ListRules.First(x => x.RuleNum==ruleNum);
			}
		}

		private void Stamp(FormsRule formsRule) {
			_dateTimeNow=_dateTimeNow.AddMinutes(1);
			formsRule.DateTStamp=_dateTimeNow;
		}

		private string ETag(long ruleNum) {
			return "\"fr"+ruleNum.ToString(CultureInfo.InvariantCulture)+"-"+_dictVersions[ruleNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private (int,string,string,string,bool,bool) Rule(int status,FormsRule formsRule) {
			(int,string,string,string,bool,bool) answer=FakeApiServer.Json(status,formsRule);
			answer.Item3=ETag(formsRule.RuleNum);
			return answer;
		}

		private static (int,string,string,string,bool,bool) Problem(int status,string code,string title,List<FieldError>? listFieldErrors=null) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-forms-"+status,
				Errors=listFieldErrors };
			return (status,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long userNum) {
			string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')+1) : "";
			Dictionary<string,string> dictQuery=query.Split('&',StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=',2))
				.ToDictionary(x => x[0],x => x.Length>1 ? Uri.UnescapeDataString(x[1]) : "",StringComparer.Ordinal);
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);//forms, rules, {num}
			lock(_lock) {
				ListCalls.Add(method+" "+path+" "+recordedRequest.GetHeader("If-Match"));
				if(!IsServed) {
					return FakeApiServer.Problem(404,"not_found","No such path.");
				}
				if(recordedRequest.Body!="") {
					ListBodies.Add(Tuple.Create(method+" "+path,recordedRequest.Body));
				}
				if(method!="GET" && UsersWithoutPermission.Contains(userNum)) {
					return Problem(403,"forbidden","Not authorized for PatientServicesSetup.");
				}
				if(method=="GET" && path=="/forms/rules") {
					int offset=int.Parse(dictQuery.GetValueOrDefault("Offset","0"),CultureInfo.InvariantCulture);
					int limit=int.Parse(dictQuery.GetValueOrDefault("Limit","100"),CultureInfo.InvariantCulture);
					List<FormsRule> listAll=ListRules.OrderBy(x => x.ItemOrder??int.MaxValue).ThenBy(x => x.RuleNum).ToList();
					FormsRuleList formsRuleList=new FormsRuleList { ServerDateTime=DateTimeOffset.UtcNow };
					formsRuleList.Items.AddRange(listAll.Skip(offset).Take(limit));
					if(offset+limit<listAll.Count) {
						formsRuleList.Next="/api/v1/forms/rules?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture);
					}
					JsonObject jsonObject=JsonNode.Parse(JsonSerializer.Serialize(formsRuleList,ApiJson.Options))!.AsObject();
					if(!jsonObject.ContainsKey("Next")) {
						jsonObject["Next"]=null;
					}
					return (200,jsonObject.ToJsonString(),"","application/json; charset=utf-8",false,false);
				}
				if(method=="POST" && path=="/forms/rules") {
					if(ConflictNext!="") {
						string title=ConflictNext;
						ConflictNext="";
						return Problem(409,"conflict",title);
					}
					FormsRuleCreate formsRuleCreate=JsonSerializer.Deserialize<FormsRuleCreate>(recordedRequest.Body,ApiJson.Options)!;
					List<FieldError> listFieldErrors=Validate(formsRuleCreate.EFormDefNum,formsRuleCreate.CodeRanges);
					if(listFieldErrors.Count>0) {
						return Problem(422,listFieldErrors[0].Code,"The rule was not saved.",listFieldErrors);
					}
					FormsRule formsRule=Add(formsRuleCreate.EFormDefNum,formsRuleCreate.Trigger,formsRuleCreate.Frequency,x => {
						x.IntervalDays=formsRuleCreate.IntervalDays;
						x.MinAge=formsRuleCreate.MinAge;
						x.MaxAge=formsRuleCreate.MaxAge;
						x.ClinicNum=formsRuleCreate.ClinicNum;
						x.AppointmentTypeNums=formsRuleCreate.AppointmentTypeNums;
						x.CodeRanges=formsRuleCreate.CodeRanges??new List<FormsCodeRange>();
						x.DiscountPlanNums=formsRuleCreate.DiscountPlanNums;
						x.ExcludeDiscountPlanNums=formsRuleCreate.ExcludeDiscountPlanNums??new List<long>();
						x.JoinedSince=formsRuleCreate.JoinedSince;
						x.UndatedSubsAfter=formsRuleCreate.UndatedSubsAfter;
						x.RequiredBeforeVisit=formsRuleCreate.RequiredBeforeVisit??true;
						x.StaffPresentOnly=formsRuleCreate.StaffPresentOnly??false;
						x.OnSigned=formsRuleCreate.OnSigned;
						x.ItemOrder=formsRuleCreate.ItemOrder??x.ItemOrder;
					});
					return Rule(201,formsRule);
				}
				if(arrayParts.Length==3 && long.TryParse(arrayParts[2],NumberStyles.None,CultureInfo.InvariantCulture,out long ruleNum)) {
					FormsRule? formsRule=ListRules.FirstOrDefault(x => x.RuleNum==ruleNum);
					if(formsRule==null) {
						return FakeApiServer.Problem(404,"not_found","No such rule.");
					}
					if(method=="GET") {
						return Rule(200,formsRule);
					}
					if(recordedRequest.GetHeader("If-Match")!=ETag(ruleNum)) {
						return Problem(412,"precondition_failed","The rule was changed by someone else.");
					}
					if(method=="DELETE") {
						ListRules.Remove(formsRule);
						return (204,"","","",false,false);
					}
					if(method=="PUT") {
						if(ConflictNext!="") {
							string title=ConflictNext;
							ConflictNext="";
							return Problem(409,"conflict",title);
						}
						FormsRuleUpdate formsRuleUpdate=JsonSerializer.Deserialize<FormsRuleUpdate>(recordedRequest.Body,ApiJson.Options)!;
						List<FieldError> listFieldErrors=Validate(formsRule.EFormDefNum,formsRuleUpdate.CodeRanges);
						if(listFieldErrors.Count>0) {
							return Problem(422,listFieldErrors[0].Code,"The rule was not saved.",listFieldErrors);
						}
						using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
						bool IsSent(string name) => jsonDocument.RootElement.TryGetProperty(name,out JsonElement _);
						if(jsonDocument.RootElement.EnumerateObject().Count()==0) {
							return Problem(400,"bad_request","Nothing to change.");
						}
						if(IsSent("Frequency")) formsRule.Frequency=formsRuleUpdate.Frequency!;
						if(IsSent("IntervalDays")) formsRule.IntervalDays=formsRuleUpdate.IntervalDays;
						if(IsSent("MinAge")) formsRule.MinAge=formsRuleUpdate.MinAge;
						if(IsSent("MaxAge")) formsRule.MaxAge=formsRuleUpdate.MaxAge;
						if(IsSent("ClinicNum")) formsRule.ClinicNum=formsRuleUpdate.ClinicNum;
						if(IsSent("AppointmentTypeNums")) formsRule.AppointmentTypeNums=formsRuleUpdate.AppointmentTypeNums;
						if(IsSent("CodeRanges")) formsRule.CodeRanges=formsRuleUpdate.CodeRanges;
						if(IsSent("DiscountPlanNums")) formsRule.DiscountPlanNums=formsRuleUpdate.DiscountPlanNums;
						if(IsSent("ExcludeDiscountPlanNums")) formsRule.ExcludeDiscountPlanNums=formsRuleUpdate.ExcludeDiscountPlanNums;
						if(IsSent("JoinedSince")) formsRule.JoinedSince=formsRuleUpdate.JoinedSince;
						if(IsSent("UndatedSubsAfter")) formsRule.UndatedSubsAfter=formsRuleUpdate.UndatedSubsAfter;
						if(IsSent("RequiredBeforeVisit")) formsRule.RequiredBeforeVisit=formsRuleUpdate.RequiredBeforeVisit;
						if(IsSent("StaffPresentOnly")) formsRule.StaffPresentOnly=formsRuleUpdate.StaffPresentOnly;
						if(IsSent("OnSigned")) formsRule.OnSigned=formsRuleUpdate.OnSigned;
						if(IsSent("ItemOrder")) formsRule.ItemOrder=formsRuleUpdate.ItemOrder;
						_dictVersions[ruleNum]++;
						Stamp(formsRule);
						return Rule(200,formsRule);
					}
				}
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
		}

		///<summary>The API's checks: the form exists; each code range's codes have the same length.</summary>
		private List<FieldError> Validate(long eFormDefNum,List<FormsCodeRange>? listCodeRanges) {
			List<FieldError> listFieldErrors=new List<FieldError>();
			if(!DictForms.ContainsKey(eFormDefNum)) {
				listFieldErrors.Add(new FieldError { Field="EFormDefNum",Code="form_not_found",Message="No such form, or it is hidden." });
			}
			List<FormsCodeRange> list=listCodeRanges??new List<FormsCodeRange>();
			for(int i=0;i<list.Count;i++) {
				if(list[i].From.Length!=list[i].To.Length) {
					listFieldErrors.Add(new FieldError { Field="CodeRanges["+i.ToString(CultureInfo.InvariantCulture)+"].To",Code="invalid_code_range",
						Message="Not the same length as From." });
				}
			}
			return listFieldErrors;
		}
	}
}
