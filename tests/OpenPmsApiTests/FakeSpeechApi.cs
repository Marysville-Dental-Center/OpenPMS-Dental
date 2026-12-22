// SCRIBE-1: the fake API's speech part (docs/specs/scribe-1-dictation.md, section 9; the specification's speech.yaml at 4078a5a): dictation jobs created
// with a new name and an Idempotency-Key (409 audio_name_taken, idempotency_mismatch), listed without their transcripts to their author, retried,
// accepted and thrown away (409 wrong_state); the transcription computer's state; the providers' devices with an ETag (412). A test plays the
// transcription service (Transcribe, Fail), refuses requests, or loses an answer on the wire. Served by FakeApiServer for /speech/ but for the review
// assistants, which FakeSettingsApi has. In memory, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	public sealed class FakeSpeechApi {
		private readonly object _lock=new object();
		private readonly Dictionary<string,(string body,long jobNum)> _dictKeys=new Dictionary<string,(string,long)>(StringComparer.Ordinal);
		private long _jobNumLast=500;
		private int _devicesVersion=1;
		public List<SpeechJob> ListJobs { get; }=new List<SpeechJob>();
		public List<SpeechDevice> ListDevices { get; private set; }=new List<SpeechDevice>();
		public SpeechTranscriber Transcriber { get; }=new SpeechTranscriber { State="Ready",Device="Gpu",DeviceName="Example GPU",Model="large-v3-q5_0" };
		///<summary>An API of before 2026-12-21 when false: no transcriber, devices or speaking provider.</summary>
		public bool IsNewer { get; set; }=true;
		public bool IsPartEnabled { get; set; }=true;
		///<summary>Every request of these operations is answered 503 while they are listed ("accept", "discard", "create", "get", "list", "retry").
		///</summary>
		public HashSet<string> HashSetDown { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>So many createSpeechJob requests are carried out, and their answers lost on the wire.</summary>
		public int CountCreateAnswersLost { get; set; }
		///<summary>A provider createSpeechJob refuses (422, hidden).</summary>
		public long ProvNumRefused { get; set; }
		///<summary>SCRIBE-1d: the practice's providers, a hidden one included: setSpeechDevices refuses any other (422 no_such_provider). Empty: not
		///checked.</summary>
		public HashSet<long> HashSetProvNums { get; }=new HashSet<long>();
		///<summary>"METHOD path" of every request.</summary>
		public List<string> ListCalls { get; }=new List<string>();

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			SystemPart systemPart=new SystemPart { Name="speech",Enabled=IsPartEnabled };
			SystemPartResourcesItem resourceJobs=new SystemPartResourcesItem { Path="/speech/jobs",Since="1.0",Operations=SpeechClient.OperationIdsJobs.ToList() };
			systemPart.Resources.Add(resourceJobs);
			if(IsNewer) {
				resourceJobs.Operations.Add("getSpeechQueue");
				resourceJobs.Features=new List<string> { "SpeakingProvider" };
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/speech/transcriber",Since="1.0",Operations=new List<string> { "getSpeechTranscriber" },
					Features=new List<string> { "TranscriberState" } });
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/speech/devices",Since="1.0",
					Operations=new List<string> { "listSpeechDevices","setSpeechDevices" } });
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/speech/phrases",Since="1.0",
					Operations=new List<string> { "transcribeSpeechPhrase" } });
			}
			systemCapabilities.Parts.Add(systemPart);
		}

		#region For the tests: the transcription service
		public SpeechJob Get(long jobNum) {
			lock(_lock) {
				return ListJobs.First(x => x.JobNum==jobNum);
			}
		}

		public void Transcribe(long jobNum,string text) {
			lock(_lock) {
				SpeechJob speechJob=ListJobs.First(x => x.JobNum==jobNum);
				speechJob.State="Ready";
				speechJob.Transcript=text;
			}
		}

		public void Fail(long jobNum,string reason) {
			lock(_lock) {
				SpeechJob speechJob=ListJobs.First(x => x.JobNum==jobNum);
				speechJob.State="Failed";
				speechJob.Failure=new SpeechFailure { Reason=reason };
			}
		}

		public void SetState(long jobNum,string state) {
			lock(_lock) {
				ListJobs.First(x => x.JobNum==jobNum).State=state;
			}
		}

		public SpeechJob Add(long authorUserNum,string state,Action<SpeechJob>? actionMore=null) {
			lock(_lock) {
				SpeechJob speechJob=new SpeechJob { JobNum=++_jobNumLast,Kind="Note",State=state,PatNum=12,AuthorUserNum=authorUserNum,
					Place=new SpeechPlace { Window="FormProcEdit",Field="Note",Keys=JsonSerializer.SerializeToElement(new Dictionary<string,long> { { "ProcNum",345 } }) },
					AudioFileName=DictationFolder.MakeName(),AudioSha256=new string('a',64),AudioSeconds=42.5m,DateTimeCreated=DateTimeOffset.UtcNow,
					DateTimeExpires=DateTimeOffset.UtcNow.AddDays(7) };
				actionMore?.Invoke(speechJob);
				ListJobs.Add(speechJob);
				return speechJob;
			}
		}
		#endregion For the tests: the transcription service

		private static (int,string,string,string,bool,bool) Problem(int status,string code,string title,string field="") {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-speech-"+status };
			if(field!="") {
				problem.Errors=new List<FieldError> { new FieldError { Field=field,Code=code,Message=title } };
			}
			return (status,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long userNum) {
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);//speech, jobs, {num}, {action}
			lock(_lock) {
				ListCalls.Add(method+" "+path);
				if(path=="/speech/transcriber" && IsNewer) {
					Transcriber.ServerDateTime=DateTimeOffset.UtcNow;
					return FakeApiServer.Json(200,Transcriber);
				}
				if(path=="/speech/phrases" && method=="POST" && IsNewer) {
					return AnswerPhrase(recordedRequest);
				}
				if(path=="/speech/devices" && IsNewer) {
					return AnswerDevices(recordedRequest,method);
				}
				if(path=="/speech/jobs/Queue" && IsNewer) {
					return FakeApiServer.Json(200,new SpeechQueue { Waiting=ListJobs.Count(x => x.State=="Waiting"),
						Transcribing=ListJobs.Count(x => x.State=="Transcribing"),ServerDateTime=DateTimeOffset.UtcNow,
						OldestWaiting=ListJobs.Where(x => x.State=="Waiting").Select(x => (DateTimeOffset?)x.DateTimeCreated).Min() });
				}
				if(path=="/speech/jobs") {
					string operation=method=="POST" ? "create" : "list";
					if(HashSetDown.Contains(operation)) {
						return Problem(503,"unavailable","The API is starting.");
					}
					return method=="POST" ? Create(recordedRequest,userNum) : List(recordedRequest,userNum);
				}
				if(arrayParts.Length<3 || arrayParts[1]!="jobs" || !long.TryParse(arrayParts[2],NumberStyles.None,CultureInfo.InvariantCulture,out long jobNum)) {
					return FakeApiServer.Problem(404,"not_found","No such path.");
				}
				string action=arrayParts.Length>3 ? arrayParts[3].ToLowerInvariant() : "get";
				if(HashSetDown.Contains(action)) {
					return Problem(503,"unavailable","The API is starting.");
				}
				SpeechJob? speechJob=ListJobs.FirstOrDefault(x => x.JobNum==jobNum && x.AuthorUserNum==userNum);
				if(speechJob==null) {
					return Problem(404,"not_found","No such dictation.");
				}
				switch(action) {
					case "get":
						return FakeApiServer.Json(200,speechJob);
					case "retry":
						if(speechJob.State!="Failed") {
							return Problem(409,"wrong_state","The dictation has not failed.");
						}
						speechJob.State="Waiting";
						speechJob.Failure=null;
						return FakeApiServer.Json(200,speechJob);
					case "accept":
						if(speechJob.State!="Ready") {
							return Problem(409,"wrong_state","The dictation is not ready.");
						}
						return Close(speechJob,"Accepted");
					case "discard":
						if(SpeechJobStates.IsClosed(speechJob.State)) {
							return Problem(409,"wrong_state","The dictation is closed.");
						}
						return Close(speechJob,"Discarded");
				}
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
		}

		///<summary>SCRIBE-5b: the text a live phrase gets; PhraseCode, when it is set, is the 503 (or, for phrase_unreadable, the 422) it is refused with.</summary>
		public string PhraseText { get; set; }="Tooth 14 facial, 3 2 3.";
		public string PhraseCode { get; set; }="";
		public SpeechPhrase? PhraseLast { get; private set; }

		private (int,string,string,string,bool,bool) AnswerPhrase(RecordedRequest recordedRequest) {
			PhraseLast=JsonSerializer.Deserialize<SpeechPhrase>(recordedRequest.Body,ApiJson.Options)!;
			return PhraseCode=="" ? FakeApiServer.Json(200,new SpeechPhraseText { Text=PhraseText,ElapsedMs=1200 })
				: Problem(PhraseCode=="phrase_unreadable" ? 422 : 503,PhraseCode,"The phrase was not transcribed.");
		}

		private static (int,string,string,string,bool,bool) Close(SpeechJob speechJob,string state) {
			speechJob.State=state;
			speechJob.Transcript=null;
			speechJob.DateTimeClosed=DateTimeOffset.UtcNow;
			return FakeApiServer.Json(200,speechJob);
		}

		private (int,string,string,string,bool,bool) Create(RecordedRequest recordedRequest,long userNum) {
			string key=recordedRequest.GetHeader("Idempotency-Key");
			if(_dictKeys.TryGetValue(key,out (string body,long jobNum) known)) {
				if(known.body!=recordedRequest.Body) {
					return Problem(409,"idempotency_mismatch","The key was used for another request.");
				}
				return Lose(FakeApiServer.Json(201,ListJobs.First(x => x.JobNum==known.jobNum)));
			}
			SpeechJobCreate speechJobCreate=JsonSerializer.Deserialize<SpeechJobCreate>(recordedRequest.Body,ApiJson.Options)!;
			if(!DictationFolder.IsName(speechJobCreate.AudioFileName) || !DictationFolder.IsSha256(speechJobCreate.AudioSha256) || speechJobCreate.PatNum<1) {
				return Problem(400,"invalid","The request is not valid.");
			}
			if(speechJobCreate.AudioSeconds>1800) {
				return Problem(422,"too_long","The recording is longer than 30 minutes.");
			}
			if(ProvNumRefused>0 && speechJobCreate.ProvNum==ProvNumRefused) {
				return Problem(422,"invalid_provider","The provider is hidden.","ProvNum");
			}
			if(ListJobs.Any(x => x.AudioFileName==speechJobCreate.AudioFileName)) {
				return Problem(409,"audio_name_taken","A dictation has this recording already.");
			}
			SpeechJob speechJob=Add(userNum,"Waiting",x => {
				x.PatNum=speechJobCreate.PatNum;
				x.AptNum=speechJobCreate.AptNum;
				x.ProvNum=speechJobCreate.ProvNum;
				x.Place=speechJobCreate.Place;
				x.AudioFileName=speechJobCreate.AudioFileName;
				x.AudioSha256=speechJobCreate.AudioSha256;
				x.AudioSeconds=speechJobCreate.AudioSeconds;
				x.Prompt=speechJobCreate.Prompt;
			});
			_dictKeys[key]=(recordedRequest.Body,speechJob.JobNum);
			return Lose(FakeApiServer.Json(201,speechJob));
		}

		private (int,string,string,string,bool,bool) Lose((int,string,string,string,bool,bool) answer) {
			if(CountCreateAnswersLost>0) {
				CountCreateAnswersLost--;
				answer.Item6=true;
			}
			return answer;
		}

		private (int,string,string,string,bool,bool) List(RecordedRequest recordedRequest,long userNum) {
			string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')+1) : "";
			Dictionary<string,string> dictQuery=query.Split('&',StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=',2))
				.ToDictionary(x => x[0],x => x.Length>1 ? Uri.UnescapeDataString(x[1]) : "",StringComparer.Ordinal);
			List<string> listStates=dictQuery.GetValueOrDefault("State","Waiting,Transcribing,Ready,Failed").Split(',').ToList();
			int offset=int.Parse(dictQuery.GetValueOrDefault("Offset","0"),CultureInfo.InvariantCulture);
			int limit=int.Parse(dictQuery.GetValueOrDefault("Limit","100"),CultureInfo.InvariantCulture);
			List<SpeechJob> listAll=ListJobs.Where(x => x.AuthorUserNum==userNum && listStates.Contains(x.State)).OrderByDescending(x => x.JobNum).ToList();
			SpeechJobList speechJobList=new SpeechJobList { ServerDateTime=DateTimeOffset.UtcNow };
			foreach(SpeechJob speechJob in listAll.Skip(offset).Take(limit)) {
				SpeechJob speechJobListed=JsonSerializer.Deserialize<SpeechJob>(JsonSerializer.Serialize(speechJob,ApiJson.Options),ApiJson.Options)!;
				speechJobListed.Transcript=null;//left out of lists
				speechJobList.Items.Add(speechJobListed);
			}
			if(offset+limit<listAll.Count) {
				speechJobList.Next="/api/v1/speech/jobs?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture);
			}
			return WithNext(speechJobList);
		}

		private (int,string,string,string,bool,bool) AnswerDevices(RecordedRequest recordedRequest,string method) {
			string eTag="\"dev-"+_devicesVersion.ToString(CultureInfo.InvariantCulture)+"\"";
			if(method=="PUT") {
				if(recordedRequest.GetHeader("If-Match")!=eTag) {
					return Problem(412,"precondition_failed","The list changed.");
				}
				List<SpeechDevice> listDevices=JsonSerializer.Deserialize<SpeechDevicesUpdate>(recordedRequest.Body,ApiJson.Options)!.Items;
				(string code,string field)=CheckDevices(listDevices);
				if(code!="") {
					return Problem(422,code,"The list was not saved.",field);
				}
				ListDevices=listDevices;
				_devicesVersion++;
				eTag="\"dev-"+_devicesVersion.ToString(CultureInfo.InvariantCulture)+"\"";
			}
			(int,string,string,string,bool,bool) answer=WithNext(new SpeechDeviceList { Items=ListDevices,ServerDateTime=DateTimeOffset.UtcNow });
			answer.Item3=eTag;
			return answer;
		}

		///<summary>What the API refuses of the list (422), with the field named: a device or a button twice, and a provider the practice never had. One
		///hidden since is accepted, so that the rest of the list can still be saved.</summary>
		private (string code,string field) CheckDevices(List<SpeechDevice> listDevices) {
			for(int i=0;i<listDevices.Count;i++) {
				string item="Items["+i.ToString(CultureInfo.InvariantCulture)+"]";
				if(listDevices.Take(i).Any(x => x.DeviceKey==listDevices[i].DeviceKey)) {
					return ("duplicate_device",item+".DeviceKey");
				}
				if(HashSetProvNums.Count>0 && !HashSetProvNums.Contains(listDevices[i].ProvNum)) {
					return ("no_such_provider",item+".ProvNum");
				}
				for(int j=0;j<listDevices[i].Buttons.Count;j++) {
					if(listDevices[i].Buttons.Take(j).Any(x => x.Button==listDevices[i].Buttons[j].Button)) {
						return ("duplicate_button",item+".Buttons["+j.ToString(CultureInfo.InvariantCulture)+"].Button");
					}
				}
			}
			return ("","");
		}

		///<summary>SCRIBE-1d: another computer saved the devices: the list's ETag moves.</summary>
		public void ChangeDevicesElsewhere(List<SpeechDevice> listDevices) {
			lock(_lock) {
				ListDevices=listDevices;
				_devicesVersion++;
			}
		}

		///<summary>Next is required by the specification, null when there is no more.</summary>
		private static (int,string,string,string,bool,bool) WithNext(object list) {
			JsonObject jsonObject=JsonNode.Parse(JsonSerializer.Serialize(list,list.GetType(),ApiJson.Options))!.AsObject();
			if(!jsonObject.ContainsKey("Next")) {
				jsonObject["Next"]=null;
			}
			return (200,jsonObject.ToJsonString(),"","application/json; charset=utf-8",false,false);
		}
	}
}
