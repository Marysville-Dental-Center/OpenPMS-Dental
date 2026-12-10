// API-SET-3: the fake API's online scheduling booking rule sets (docs/specs/api-practice-settings.md, section 5; the specification's SchedulingRules
// operations): list paged by Offset and Limit; create (422 for an appointment type or a late fee code that does not exist, each field in the problem's
// errors; 409 once when a test asks); get with an ETag; update with If-Match (412 when changed elsewhere), each field sent replacing the one held (a
// list or a part whole, a null clearing it); delete with If-Match; PatientServicesSetup on every save (403 for the users a test names). SREL-2: a
// provider's defaults naming an operatory that does not exist are refused (422, Releases.Presets[i].OperatoryNums). Listed in the
// capabilities' "scheduling" part while IsServed. In memory, synthetic data only. Served by FakeApiServer for /scheduling/rules when a test gives the
// server one (FakeApiServer.SchedulingRules).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsApi.Tests {
	public sealed class FakeSchedulingRulesApi {
		private readonly object _lock=new object();
		private long _numLast=300;
		private readonly Dictionary<long,int> _dictVersions=new Dictionary<long,int>();
		private DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,1,9,0,0,TimeSpan.FromHours(-8));
		public List<SchedulingRule> ListRules { get; }=new List<SchedulingRule>();
		///<summary>The appointment types that exist; a visit type or reason naming another is refused (422).</summary>
		public HashSet<long> AppointmentTypeNums { get; }=new HashSet<long> { 8,9,10,11,12 };
		///<summary>The procedure codes that exist; a late fee code naming another is refused (422).</summary>
		public HashSet<string> ProcCodes { get; }=new HashSet<string>(StringComparer.Ordinal) { "D9986","D9987" };
		///<summary>SREL-2: the operatories that exist; a provider's defaults naming another are refused (422).</summary>
		public HashSet<long> OperatoryNums { get; }=new HashSet<long> { 1,2,3,4 };
		///<summary>Whether the capabilities list the five operations (a "scheduling" part).</summary>
		public bool IsServed { get; set; }=true;
		///<summary>The capabilities' "scheduling" part's Enabled.</summary>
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
			SystemPart systemPart=new SystemPart { Name="scheduling",Enabled=IsPartEnabled };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/scheduling/rules",Since="1.0",Operations=SchedulingRulesClient.OperationIds.ToList() });
			systemCapabilities.Parts.Add(systemPart);
		}

		///<summary>A rule set as the API holds it (fictional): weekdays 08:00 to 17:00 with a lunch break, two visit types, the parts the API fills in
		///(Links, Releases, Requests.MaxPreferredTimes) set; actionMore changes it before it is stored.</summary>
		public SchedulingRule Add(string name,Action<SchedulingRule>? actionMore=null) {
			lock(_lock) {
				SchedulingRule schedulingRule=new SchedulingRule {
					RuleNum=++_numLast,Name=name,IsEnabled=true,ClinicNum=1,
					Audiences=new List<string> { SchedulingAudiences.ExistingPatient,SchedulingAudiences.NewPatient },
					OperatoryNums=new List<long> { 2,1 },
					VisitTypes=new List<SchedulingVisitTypeRule> {
						new SchedulingVisitTypeRule { AppointmentTypeNum=9,Audiences=new List<string> { SchedulingAudiences.ExistingPatient },Mode="Book",IsDefault=true },
						new SchedulingVisitTypeRule { AppointmentTypeNum=8,Label="First visit",Audiences=new List<string> { SchedulingAudiences.NewPatient },Mode="Both",
							ProvNums=new List<long> { 3 } },
					},
					SlotStep="00:30:00",LeadTime="02:00:00",MaxDaysAhead=60,
					Links=new SchedulingLinkRules { LifetimeDays=21,ConfirmValidDaysAfter=3 },
					Releases=new SchedulingReleaseRules { Enabled=true,DefaultLatestDays=30 },
					Requests=new SchedulingRequestRules { TaskListNum=21,Length="01:00:00",MaxPreferredTimes=3,RecallHoldDays=30,
						ReasonTypes=new List<SchedulingRequestRulesReasonTypesItem> { new SchedulingRequestRulesReasonTypesItem { Reason="Toothache",AppointmentTypeNum=11 } } },
					Cancellation=new SchedulingCancellationRule { PatientMayCancel=true,Window="24:00:00",FeeProcCode="D9987",FeeMode="Flat" },
				};
				foreach(string day in SchedulingWeekdays.All.Take(5)) {
					schedulingRule.Days.Add(new SchedulingDayRule { Day=day,Open="08:00",Close="17:00",
						Breaks=new List<SchedulingTimeRange> { new SchedulingTimeRange { Start="12:00",End="13:00" } } });
				}
				actionMore?.Invoke(schedulingRule);
				Stamp(schedulingRule);
				ListRules.Add(schedulingRule);
				_dictVersions[schedulingRule.RuleNum]=1;
				return schedulingRule;
			}
		}

		///<summary>A save on another computer: the rule set's version and time stamp move.</summary>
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

		public SchedulingRule Get(long ruleNum) {
			lock(_lock) {
				return ListRules.First(x => x.RuleNum==ruleNum);
			}
		}

		private void Stamp(SchedulingRule schedulingRule) {
			_dateTimeNow=_dateTimeNow.AddMinutes(1);
			schedulingRule.DateTStamp=_dateTimeNow;
		}

		private string ETag(long ruleNum) {
			return "\"sr"+ruleNum.ToString(CultureInfo.InvariantCulture)+"-"+_dictVersions[ruleNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private (int,string,string,string,bool,bool) Rule(int status,SchedulingRule schedulingRule) {
			(int,string,string,string,bool,bool) answer=FakeApiServer.Json(status,schedulingRule);
			answer.Item3=ETag(schedulingRule.RuleNum);
			return answer;
		}

		private static (int,string,string,string,bool,bool) Problem(int status,string code,string title,List<FieldError>? listFieldErrors=null) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-rules-"+status,
				Errors=listFieldErrors };
			return (status,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long userNum) {
			string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')+1) : "";
			Dictionary<string,string> dictQuery=query.Split('&',StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=',2))
				.ToDictionary(x => x[0],x => x.Length>1 ? Uri.UnescapeDataString(x[1]) : "",StringComparer.Ordinal);
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);//scheduling, rules, {num}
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
				if(method=="GET" && path=="/scheduling/rules") {
					int offset=int.Parse(dictQuery.GetValueOrDefault("Offset","0"),CultureInfo.InvariantCulture);
					int limit=int.Parse(dictQuery.GetValueOrDefault("Limit","100"),CultureInfo.InvariantCulture);
					List<SchedulingRule> listAll=ListRules.OrderBy(x => x.RuleNum).ToList();
					SchedulingRuleList schedulingRuleList=new SchedulingRuleList { ServerDateTime=DateTimeOffset.UtcNow };
					schedulingRuleList.Items.AddRange(listAll.Skip(offset).Take(limit));
					if(offset+limit<listAll.Count) {
						schedulingRuleList.Next="/api/v1/scheduling/rules?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture);
					}
					JsonObject jsonObject=JsonNode.Parse(JsonSerializer.Serialize(schedulingRuleList,ApiJson.Options))!.AsObject();
					if(!jsonObject.ContainsKey("Next")) {
						jsonObject["Next"]=null;
					}
					return (200,jsonObject.ToJsonString(),"","application/json; charset=utf-8",false,false);
				}
				if(method=="POST" && path=="/scheduling/rules") {
					if(ConflictNext!="") {
						string title=ConflictNext;
						ConflictNext="";
						return Problem(409,"conflict",title);
					}
					JsonObject jsonObjectBody=JsonNode.Parse(recordedRequest.Body)!.AsObject();
					jsonObjectBody["RuleNum"]=0;
					jsonObjectBody["IsEnabled"]??=true;
					SchedulingRule schedulingRuleNew=jsonObjectBody.Deserialize<SchedulingRule>(ApiJson.Options)!;
					List<FieldError> listFieldErrors=Validate(schedulingRuleNew);
					if(listFieldErrors.Count>0) {
						return Problem(422,listFieldErrors[0].Code,"The rule set was not saved.",listFieldErrors);
					}
					schedulingRuleNew.RuleNum=++_numLast;
					//The API's defaults for what the program never sends.
					schedulingRuleNew.Links??=new SchedulingLinkRules { LifetimeDays=21,ConfirmValidDaysAfter=3 };
					schedulingRuleNew.Releases??=new SchedulingReleaseRules();
					if(schedulingRuleNew.Requests!=null) {
						schedulingRuleNew.Requests.MaxPreferredTimes??=3;
					}
					Stamp(schedulingRuleNew);
					ListRules.Add(schedulingRuleNew);
					_dictVersions[schedulingRuleNew.RuleNum]=1;
					return Rule(201,schedulingRuleNew);
				}
				if(arrayParts.Length==3 && long.TryParse(arrayParts[2],NumberStyles.None,CultureInfo.InvariantCulture,out long ruleNum)) {
					SchedulingRule? schedulingRule=ListRules.FirstOrDefault(x => x.RuleNum==ruleNum);
					if(schedulingRule==null) {
						return FakeApiServer.Problem(404,"not_found","No such rule set.");
					}
					if(method=="GET") {
						return Rule(200,schedulingRule);
					}
					if(recordedRequest.GetHeader("If-Match")!=ETag(ruleNum)) {
						return Problem(412,"precondition_failed","The rule set was changed by someone else.");
					}
					if(method=="DELETE") {
						ListRules.Remove(schedulingRule);
						return (204,"","","",false,false);
					}
					if(method=="PUT") {
						if(ConflictNext!="") {
							string title=ConflictNext;
							ConflictNext="";
							return Problem(409,"conflict",title);
						}
						JsonObject jsonObjectChanges=JsonNode.Parse(recordedRequest.Body)!.AsObject();
						if(jsonObjectChanges.Count==0) {
							return Problem(400,"bad_request","Nothing to change.");
						}
						JsonObject jsonObjectRule=JsonSerializer.SerializeToNode(schedulingRule,ApiJson.Options)!.AsObject();
						foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectChanges) {
							jsonObjectRule[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
						}
						SchedulingRule schedulingRuleChanged=jsonObjectRule.Deserialize<SchedulingRule>(ApiJson.Options)!;
						List<FieldError> listFieldErrors=Validate(schedulingRuleChanged);
						if(listFieldErrors.Count>0) {
							return Problem(422,listFieldErrors[0].Code,"The rule set was not saved.",listFieldErrors);
						}
						ListRules[ListRules.IndexOf(schedulingRule)]=schedulingRuleChanged;
						_dictVersions[ruleNum]++;
						Stamp(schedulingRuleChanged);
						return Rule(200,schedulingRuleChanged);
					}
				}
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
		}

		///<summary>The API's checks this fake makes: each visit type's and reason's appointment type exists; the late fee code exists.</summary>
		private List<FieldError> Validate(SchedulingRule schedulingRule) {
			List<FieldError> listFieldErrors=new List<FieldError>();
			for(int i=0;i<schedulingRule.VisitTypes.Count;i++) {
				if(!AppointmentTypeNums.Contains(schedulingRule.VisitTypes[i].AppointmentTypeNum)) {
					listFieldErrors.Add(new FieldError { Field="VisitTypes["+i.ToString(CultureInfo.InvariantCulture)+"].AppointmentTypeNum",
						Code="appointment_type_not_found",Message="No such appointment type, or it is hidden." });
				}
			}
			string? feeProcCode=schedulingRule.Cancellation?.FeeProcCode;
			if(feeProcCode!=null && !ProcCodes.Contains(feeProcCode)) {
				listFieldErrors.Add(new FieldError { Field="Cancellation.FeeProcCode",Code="proc_code_not_found",Message="No such procedure code." });
			}
			List<SchedulingReleasePreset> listPresets=schedulingRule.Releases?.Presets??new List<SchedulingReleasePreset>();
			for(int i=0;i<listPresets.Count;i++) {
				if((listPresets[i].OperatoryNums??new List<long>()).Any(x => !OperatoryNums.Contains(x))) {
					listFieldErrors.Add(new FieldError { Field="Releases.Presets["+i.ToString(CultureInfo.InvariantCulture)+"].OperatoryNums",
						Code="operatory_not_found",Message="No such operatory." });
				}
			}
			return listFieldErrors;
		}
	}
}
