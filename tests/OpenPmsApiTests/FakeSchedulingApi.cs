// SREL-1: the scheduling releases part of the fake OpenPMS API (docs/specs/scheduling-releases.md): list by patient or state, paged by Offset and
// Limit; create; get with an ETag; update and withdraw with If-Match (412 when changed elsewhere, 422 when the release is not open); hand to staff;
// the preview of the options. The planned appointment's priority follows the urgency, as the API sets it. In memory, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsApi.Tests {
	public sealed class FakeSchedulingApi {
		private readonly object _lock=new object();
		private long _numLast=100;
		public List<SchedulingRelease> ListReleases { get; }=new List<SchedulingRelease>();
		private readonly Dictionary<long,int> _dictVersions=new Dictionary<long,int>();
		///<summary>The planned appointments' priority as the API sets it from the urgency: AptNum to "ASAP" or "Normal".</summary>
		public Dictionary<long,string> DictPriorities { get; }=new Dictionary<long,string>();
		///<summary>The count the preview answers, and what it says would hold the release back.</summary>
		public int PreviewCount { get; set; }=12;
		public List<string> ListPreviewWaitingFor { get; }=new List<string>();
		///<summary>Bodies the program sent, by "METHOD path".</summary>
		public List<Tuple<string,string>> ListBodies { get; }=new List<Tuple<string,string>>();
		public DateOnly Today { get; set; }=new DateOnly(2026,3,2);
		///<summary>SREL-3: the capabilities list the feature AnyTime for /scheduling/releases (false: a server older than it).</summary>
		public bool IsAnyTimeServed { get; set; }=true;

		public static SystemPart MakePart(params string[] arrayExcept) {
			SystemPart systemPart=new SystemPart { Name="scheduling",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/scheduling/releases",Since="1.0",
				Operations=SchedulingReleaseApiClient.OperationIds.Concat(new[] { ApiOperations.ListSchedulingReleaseSlots.OperationId })
					.Except(arrayExcept).ToList() });
			return systemPart;
		}

		///<summary>The part as this fake serves it: with the feature AnyTime when IsAnyTimeServed.</summary>
		public SystemPart MakeServedPart() {
			SystemPart systemPart=MakePart();
			if(IsAnyTimeServed) {
				systemPart.Resources[0].Features=new List<string> { SchedulingReleaseApiClient.FeatureAnyTime };
			}
			return systemPart;
		}

		///<summary>SREL-3, as the API checks AnyTime: only for a release the patient books, and with no operatories or windows.</summary>
		private static bool IsAnyTimeRefused(bool? anyTime,string mode,List<long>? listOperatoryNums,List<SchedulingReleaseWindow>? listWindows) {
			return anyTime==true && (mode!=SchedulingReleaseLogic.ModeSelf || (listOperatoryNums?.Count??0)>0 || (listWindows?.Count??0)>0);
		}

		///<summary>Adds a release as the API holds it, returning it.</summary>
		public SchedulingRelease Add(long patNum,long plannedAptNum,string mode,string state,DateOnly dateLatest,string urgency="Routine") {
			lock(_lock) {
				SchedulingRelease schedulingRelease=new SchedulingRelease { ReleaseNum=++_numLast,PatNum=patNum,PlannedAptNum=plannedAptNum,Mode=mode,
					State=state,ProvNum=3,DateEarliest=Today.AddDays(1),DateLatest=dateLatest,DateTimeCreated=DateTimeOffset.UtcNow.AddMinutes(_numLast),
					Preferences=mode==SchedulingReleaseLogic.ModeStaff ? new SchedulingReleasePreferences { Urgency=urgency } : null,
					Windows=mode==SchedulingReleaseLogic.ModeSelf ? new List<SchedulingReleaseWindow>() : null };
				ListReleases.Add(schedulingRelease);
				_dictVersions[schedulingRelease.ReleaseNum]=1;
				return schedulingRelease;
			}
		}

		///<summary>Moves a release's version, as a save on another computer does.</summary>
		public void ChangeElsewhere(long releaseNum) {
			lock(_lock) {
				_dictVersions[releaseNum]++;
			}
		}

		private string ETag(long releaseNum) {
			return "\"r"+_dictVersions[releaseNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private (int,string,string,string,bool,bool) Release(int status,SchedulingRelease schedulingRelease) {
			(int,string,string,string,bool,bool) answer=FakeApiServer.Json(status,schedulingRelease);
			answer.Item3=ETag(schedulingRelease.ReleaseNum);
			return answer;
		}

		private void SetPriority(SchedulingRelease schedulingRelease) {
			if(schedulingRelease.Mode==SchedulingReleaseLogic.ModeStaff) {
				DictPriorities[schedulingRelease.PlannedAptNum]=SchedulingReleaseLogic.IsAsap(schedulingRelease.Preferences?.Urgency) ? "ASAP" : "Normal";
			}
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path) {
			string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')+1) : "";
			Dictionary<string,string> dictQuery=query.Split('&',StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=',2))
				.ToDictionary(x => x[0],x => x.Length>1 ? Uri.UnescapeDataString(x[1]) : "",StringComparer.Ordinal);
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);//scheduling, releases, {num}|Preview, Withdraw
			lock(_lock) {
				if(recordedRequest.Body!="") {
					ListBodies.Add(Tuple.Create(method+" "+path,recordedRequest.Body));
				}
				if(method=="GET" && path=="/scheduling/releases") {
					int offset=int.Parse(dictQuery.GetValueOrDefault("Offset","0"),CultureInfo.InvariantCulture);
					int limit=int.Parse(dictQuery.GetValueOrDefault("Limit","100"),CultureInfo.InvariantCulture);
					IEnumerable<SchedulingRelease> listMatch=ListReleases;
					if(dictQuery.TryGetValue("PatNum",out string? patNum)) {
						listMatch=listMatch.Where(x => x.PatNum.ToString(CultureInfo.InvariantCulture)==patNum);
					}
					if(dictQuery.TryGetValue("State",out string? state)) {
						listMatch=listMatch.Where(x => x.State==state);
					}
					List<SchedulingRelease> listAll=listMatch.ToList();
					SchedulingReleaseList schedulingReleaseList=new SchedulingReleaseList { ServerDateTime=DateTimeOffset.UtcNow };
					schedulingReleaseList.Items.AddRange(listAll.Skip(offset).Take(limit));
					if(offset+limit<listAll.Count) {
						schedulingReleaseList.Next="/api/v1/scheduling/releases?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture);
					}
					//Next is required and null on the last page: written as the API writes it (the shared options leave nulls out).
					System.Text.Json.Nodes.JsonObject jsonObject=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(schedulingReleaseList,ApiJson.Options))!.AsObject();
					if(!jsonObject.ContainsKey("Next")) {
						jsonObject["Next"]=null;
					}
					return (200,jsonObject.ToJsonString(),"","application/json; charset=utf-8",false,false);
				}
				if(method=="POST" && path=="/scheduling/releases") {
					SchedulingReleaseCreate create=JsonSerializer.Deserialize<SchedulingReleaseCreate>(recordedRequest.Body,ApiJson.Options)!;
					if(ListReleases.Any(x => x.PlannedAptNum==create.PlannedAptNum && SchedulingReleaseLogic.IsOpen(x))) {
						return FakeApiServer.Problem(409,"release_exists","This planned appointment already has an open release.");
					}
					if(IsAnyTimeRefused(create.AnyTime,create.Mode,create.OperatoryNums,create.Windows)) {
						return FakeApiServer.Problem(422,"not_allowed","Any time is for a release the patient books, without operatories or times.");
					}
					SchedulingRelease schedulingRelease=Add(create.PatNumOrZero(),create.PlannedAptNum,create.Mode,SchedulingReleaseLogic.StateOpen,
						create.DateLatest??Today.AddDays(60),create.Preferences?.Urgency??"Routine");
					schedulingRelease.ProvNum=create.ProvNum??3;
					schedulingRelease.OperatoryNums=create.OperatoryNums;
					schedulingRelease.Windows=create.Windows;
					schedulingRelease.AnyTime=create.AnyTime==true;
					schedulingRelease.DateEarliest=create.DateEarliest??Today.AddDays(1);
					schedulingRelease.After=create.After;
					schedulingRelease.NotePatient=create.NotePatient;
					schedulingRelease.NoteStaff=create.NoteStaff;
					schedulingRelease.Preferences=create.Preferences;
					SetPriority(schedulingRelease);
					return Release(201,schedulingRelease);
				}
				if(method=="POST" && path=="/scheduling/releases/Preview") {
					SchedulingReleasePreview preview=new SchedulingReleasePreview { Count=PreviewCount,From=DateOnly.Parse(dictQuery["From"],CultureInfo.InvariantCulture),
						ServerDateTime=DateTimeOffset.UtcNow };
					preview.To=preview.From.AddDays(int.Parse(dictQuery.GetValueOrDefault("Days","21"),CultureInfo.InvariantCulture)-1);
					preview.WaitingFor.AddRange(ListPreviewWaitingFor);
					return FakeApiServer.Json(200,preview);
				}
				if(arrayParts.Length>=3 && long.TryParse(arrayParts[2],NumberStyles.None,CultureInfo.InvariantCulture,out long releaseNum)) {
					SchedulingRelease? schedulingRelease=ListReleases.FirstOrDefault(x => x.ReleaseNum==releaseNum);
					if(schedulingRelease==null) {
						return FakeApiServer.Problem(404,"not_found","No such release.");
					}
					if(method=="GET" && arrayParts.Length==3) {
						return Release(200,schedulingRelease);
					}
					if(recordedRequest.GetHeader("If-Match")!=ETag(releaseNum)) {
						return FakeApiServer.Problem(412,"precondition_failed","The release was changed by someone else.");
					}
					if(!SchedulingReleaseLogic.IsOpen(schedulingRelease)) {
						return FakeApiServer.Problem(422,"release_not_open","This release is no longer open.");
					}
					if(method=="PUT" && arrayParts.Length==3) {
						SchedulingReleaseUpdate update=JsonSerializer.Deserialize<SchedulingReleaseUpdate>(recordedRequest.Body,ApiJson.Options)!;
						using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
						bool IsNull(string name) => jsonDocument.RootElement.TryGetProperty(name,out JsonElement element) && element.ValueKind==JsonValueKind.Null;
						if(IsAnyTimeRefused(update.AnyTime,schedulingRelease.Mode,update.OperatoryNums,update.Windows)
							|| (update.AnyTime==null && schedulingRelease.AnyTime==true && (update.OperatoryNums!=null || update.Windows!=null)))
						{
							return FakeApiServer.Problem(422,"not_allowed","Any time is for a release the patient books, without operatories or times.");
						}
						schedulingRelease.ProvNum=update.ProvNum??schedulingRelease.ProvNum;
						if(update.AnyTime==true) {
							schedulingRelease.AnyTime=true;
							schedulingRelease.OperatoryNums=new List<long>();
							schedulingRelease.Windows=new List<SchedulingReleaseWindow>();
						}
						else if(update.AnyTime==false) {
							schedulingRelease.AnyTime=false;
						}
						schedulingRelease.OperatoryNums=update.OperatoryNums??schedulingRelease.OperatoryNums;
						schedulingRelease.Windows=update.Windows??schedulingRelease.Windows;
						schedulingRelease.DateEarliest=update.DateEarliest??schedulingRelease.DateEarliest;
						schedulingRelease.DateLatest=update.DateLatest??schedulingRelease.DateLatest;
						schedulingRelease.After=IsNull("After") ? null : update.After??schedulingRelease.After;
						schedulingRelease.NotePatient=IsNull("NotePatient") ? null : update.NotePatient??schedulingRelease.NotePatient;
						schedulingRelease.NoteStaff=IsNull("NoteStaff") ? null : update.NoteStaff??schedulingRelease.NoteStaff;
						schedulingRelease.Preferences=update.Preferences??schedulingRelease.Preferences;
						if(schedulingRelease.State==SchedulingReleaseLogic.StateExhausted && (update.Windows!=null || update.DateLatest!=null)) {
							schedulingRelease.State=SchedulingReleaseLogic.StateOpen;//new options reopen it
						}
						_dictVersions[releaseNum]++;
						SetPriority(schedulingRelease);
						return Release(200,schedulingRelease);
					}
					if(method=="POST" && arrayParts.Length==4 && arrayParts[3]=="Withdraw") {
						WithdrawSchedulingReleaseRequest request=JsonSerializer.Deserialize<WithdrawSchedulingReleaseRequest>(recordedRequest.Body,ApiJson.Options)!;
						schedulingRelease.State=SchedulingReleaseLogic.StateWithdrawn;
						_dictVersions[releaseNum]++;
						if(request.HandToStaff==true) {
							if(schedulingRelease.Mode!=SchedulingReleaseLogic.ModeSelf) {
								return FakeApiServer.Problem(422,"not_self_schedule","Only a release the patient books can be handed to staff.");
							}
							SchedulingRelease releaseStaff=Add(schedulingRelease.PatNum,schedulingRelease.PlannedAptNum,SchedulingReleaseLogic.ModeStaff,
								SchedulingReleaseLogic.StateOpen,schedulingRelease.DateLatest,request.Preferences?.Urgency??"Routine");
							releaseStaff.Preferences=request.Preferences??releaseStaff.Preferences;
							releaseStaff.NoteStaff=request.NoteStaff;
							SetPriority(releaseStaff);
							return Release(200,releaseStaff);
						}
						return Release(200,schedulingRelease);
					}
				}
				return FakeApiServer.Problem(404,"not_found","No such resource.");
			}
		}
	}

	internal static class SchedulingReleaseCreateExtensions {
		///<summary>The fake has no appointments table: the patient of a planned appointment is its number divided by 10 (tests use 10x numbers).</summary>
		public static long PatNumOrZero(this SchedulingReleaseCreate create) {
			return create.PlannedAptNum/10;
		}
	}
}
