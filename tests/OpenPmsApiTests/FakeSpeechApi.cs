// SCRIBE-1: the fake API's speech part (docs/specs/scribe-1-dictation.md, section 9; the specification's speech.yaml at 4078a5a): dictation jobs created
// with a new name and an Idempotency-Key (409 audio_name_taken, idempotency_mismatch), listed without their transcripts to their author, retried,
// accepted and thrown away (409 wrong_state); the transcription computer's state; the providers' devices with an ETag (412). A test plays the
// transcription service (Transcribe, Fail), refuses requests, or loses an answer on the wire. SCRIBE-3: drafts of a Ready job as createSpeechDraft makes
// them (the kinds a job takes, the bounds of the lists, one draft of a kind kept on the job), their content given by the test (DraftKit). SCRIBE-7: a job of
// kind Document has no recording, but its source text, and is Ready at once (64ebad2; Feature Aftercare when HasAftercare). SCRIBE-8: a
// patient's answers on recording a visit, the newest first (409 consent_text_changed), and what a job of a recorded visit needs (409 ambient_off,
// no_consent; 422 not_an_ambient_appointment, no_such_appointment, too_long). Served by FakeApiServer for /speech/ but for the review
// assistants, which FakeSettingsApi has. SCRIBE-API: the other Features of 8a4a1db (TemplateAnswers, Segments, DocumentChange, PlaceholderKinds), each of
// which a test can take away: what the program then sends of it is refused, as an older API does. In memory, synthetic data only.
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
		public bool HasPracticeTerms { get; set; }=true;
		public SpeechTranscriber Transcriber { get; }=new SpeechTranscriber { State="Ready",Device="Gpu",DeviceName="Example GPU",Model="large-v3-q5_0" };
		///<summary>An API of before 2026-12-21 when false: no transcriber, devices or speaking provider.</summary>
		public bool IsNewer { get; set; }=true;
		public bool IsPartEnabled { get; set; }=true;
		///<summary>Every request of these operations is answered 503 while they are listed ("accept", "discard", "create", "get", "list", "retry").
		///</summary>
		public HashSet<string> HashSetDown { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>So many createSpeechJob requests are carried out, and their answers lost on the wire.</summary>
		public int CountCreateAnswersLost { get; set; }
		///<summary>Called once a job was made, before its answer goes back: what staff do meanwhile.</summary>
		public Action ActionJobMade { get; set; }=() => { };
		///<summary>A provider createSpeechJob refuses (422, hidden).</summary>
		public long ProvNumRefused { get; set; }
		///<summary>SCRIBE-1d: the practice's providers, a hidden one included: setSpeechDevices refuses any other (422 no_such_provider). Empty: not
		///checked.</summary>
		public HashSet<long> HashSetProvNums { get; }=new HashSet<long>();
		///<summary>SCRIBE-3: createSpeechDraft is served; the practice's setting (409 drafts_off).</summary>
		public bool HasDrafts { get; set; }=true;
		public bool AreDraftsOn { get; set; }=true;
		///<summary>SCRIBE-7: Feature Aftercare; without it a draft's Aftercare is refused as unknown.</summary>
		public bool HasAftercare { get; set; }=true;
		///<summary>SCRIBE-API: Feature TemplateAnswers; without it Several is refused as unknown, and a Note is filled into no template.</summary>
		public bool HasTemplateAnswers { get; set; }=true;
		///<summary>SCRIBE-API: Feature Segments; without it Transcribe's passages are not kept.</summary>
		public bool HasSegments { get; set; }=true;
		public bool HasDocumentChange { get; set; }=true;
		public bool HasPlaceholderKinds { get; set; }=true;
		///<summary>What the language model answers: the Content for a request, given the transcript.</summary>
		public Func<SpeechDraftRequest,string,JsonNode> FuncDraft { get; set; }=(x,y) => new JsonObject();
		///<summary>What createSpeechDraft refuses with (status and code), "" for nothing.</summary>
		public (int status,string code) DraftRefusal { get; set; }=(0,"");
		///<summary>The bodies of the createSpeechDraft requests, as they came.</summary>
		public List<string> ListDraftBodies { get; }=new List<string>();
		#region SCRIBE-8: recorded visits
		///<summary>listSpeechConsents and recordSpeechConsent are served.</summary>
		public bool HasConsents { get; set; }=true;
		///<summary>The answers recorded, the oldest first.</summary>
		public List<SpeechConsent> ListConsents { get; }=new List<SpeechConsent>();
		///<summary>The version of the practice's consent text.</summary>
		public int ConsentVersion { get; set; }=1;
		public bool IsAmbientOn { get; set; }=true;
		public int AmbientMaxMinutes { get; set; }=60;
		public HashSet<long> HashSetAmbientTypes { get; }=new HashSet<long>();
		///<summary>The type and patient of each appointment there is.</summary>
		public Dictionary<long,(long type,long patNum)> DictAppointments { get; }=new Dictionary<long,(long type,long patNum)>();
		///<summary>What listSpeechConsents answers instead, for a hostile answer.</summary>
		public Func<object>? FuncConsentsAnswer { get; set; }

		public SpeechConsent AddConsent(long patNum,bool isAgreed,int version,long userNum=9) {
			lock(_lock) {
				SpeechConsent speechConsent=new SpeechConsent { ConsentNum=ListConsents.Count+1,PatNum=patNum,Agreed=isAgreed,ConsentTextVersion=version,
					UserNum=userNum,DateTimeRecorded=new DateTimeOffset(2026,12,21,17,41,0,TimeSpan.Zero) };
				ListConsents.Add(speechConsent);
				return speechConsent;
			}
		}

		private (int,string,string,string,bool,bool) AnswerConsents(RecordedRequest recordedRequest,string method,long userNum) {
			if(HashSetDown.Contains(method=="POST" ? "recordconsent" : "consents")) {
				return Problem(503,"unavailable","The API is starting.");
			}
			if(method=="POST") {
				SpeechConsentCreate speechConsentCreate=JsonSerializer.Deserialize<SpeechConsentCreate>(recordedRequest.Body,ApiJson.Options)!;
				if(speechConsentCreate.ConsentTextVersion!=ConsentVersion) {
					return Problem(409,"consent_text_changed","The consent text has changed; show the current one");
				}
				return FakeApiServer.Json(201,AddConsent(speechConsentCreate.PatNum,speechConsentCreate.Agreed,ConsentVersion,userNum));
			}
			if(FuncConsentsAnswer!=null) {
				return WithNext(FuncConsentsAnswer());
			}
			string number=recordedRequest.PathAndQuery.Split("PatNum=")[1].Split('&')[0];
			long patNum=long.Parse(number,CultureInfo.InvariantCulture);
			return WithNext(new SpeechConsentList { ServerDateTime=DateTimeOffset.UtcNow,
				Items=ListConsents.Where(x => x.PatNum==patNum).OrderByDescending(x => x.ConsentNum).ToList() });
		}

		///<summary>What createSpeechJob refuses of a recorded visit, in the API's order; status 0 for nothing.</summary>
		private (int status,string code) GetAmbientRefusal(SpeechJobCreate speechJobCreate) {
			if(!DictAppointments.TryGetValue(speechJobCreate.AptNum??0,out (long type,long patNum) appointment) || appointment.patNum!=speechJobCreate.PatNum) {
				return (422,"no_such_appointment");
			}
			if(speechJobCreate.AudioSeconds>AmbientMaxMinutes*60) {
				return (422,"too_long");
			}
			if(!IsAmbientOn) {
				return (409,"ambient_off");
			}
			if(ListConsents.LastOrDefault(x => x.PatNum==speechJobCreate.PatNum)?.Agreed!=true) {
				return (409,"no_consent");
			}
			return HashSetAmbientTypes.Contains(appointment.type) ? (0,"") : (422,"not_an_ambient_appointment");
		}
		#endregion SCRIBE-8: recorded visits
		///<summary>"METHOD path" of every request.</summary>
		public List<string> ListCalls { get; }=new List<string>();

		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			SystemPart systemPart=new SystemPart { Name="speech",Enabled=IsPartEnabled };
			SystemPartResourcesItem resourceJobs=new SystemPartResourcesItem { Path="/speech/jobs",Since="1.0",Operations=SpeechClient.OperationIdsJobs.ToList() };
			systemPart.Resources.Add(resourceJobs);
			if(HasDrafts) {
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/speech/jobs/{JobNum}/Drafts",Since="1.0",
					Operations=new List<string> { "createSpeechDraft" } });
			}
			if(HasConsents) {
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/speech/consents",Since="1.0",
					Operations=new List<string> { "listSpeechConsents","recordSpeechConsent" } });
			}
			if(IsNewer) {
				resourceJobs.Operations.Add("getSpeechQueue");
				resourceJobs.Features=new List<string> { "SpeakingProvider" };
				if(HasAftercare) {
					resourceJobs.Features.Add("Aftercare");
				}
				foreach((bool isServed,string feature) in new[] { (HasTemplateAnswers,"TemplateAnswers"),(HasSegments,"Segments"),(HasDocumentChange,"DocumentChange"),
					(HasPlaceholderKinds,"PlaceholderKinds") })
				{
					if(isServed) {
						resourceJobs.Features.Add(feature);
					}
				}
				systemPart.Resources.Add(new SystemPartResourcesItem { Path="/speech/transcriber",Since="1.0",Operations=new List<string> { "getSpeechTranscriber" },
					Features=HasPracticeTerms ? new List<string> { "TranscriberState","PracticeTerms" } : new List<string> { "TranscriberState" } });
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

		///<summary>passages: what was said in one go, and when, as the transcription service posts it; null for none.</summary>
		public void Transcribe(long jobNum,string text,IEnumerable<(string text,decimal start,decimal end)>? passages=null) {
			lock(_lock) {
				SpeechJob speechJob=ListJobs.First(x => x.JobNum==jobNum);
				speechJob.State="Ready";
				speechJob.Transcript=text;
				speechJob.Segments=!HasSegments || passages==null ? null
					: passages.Select(x => new SpeechJobSegmentsItem { Text=x.text,Start=x.start,End=x.end }).ToList();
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
					Transcriber.PracticeTerms=recordedRequest.PathAndQuery.Contains("PracticeTerms=true",StringComparison.Ordinal) ? new List<string> { "PFM","Comp" } : null;
					return FakeApiServer.Json(200,Transcriber);
				}
				if(path=="/speech/phrases" && method=="POST" && IsNewer) {
					return AnswerPhrase(recordedRequest);
				}
				if(path=="/speech/consents" && HasConsents) {
					return AnswerConsents(recordedRequest,method,userNum);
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
						speechJob.AcceptedDraftKind=JsonSerializer.Deserialize<SpeechAccept>(recordedRequest.Body,ApiJson.Options)!.DraftKind;
						return Close(speechJob,"Accepted");
					case "drafts":
						return Draft(recordedRequest,speechJob);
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
			speechJob.Segments=null;
			speechJob.Drafts=null;
			speechJob.DateTimeClosed=DateTimeOffset.UtcNow;
			return FakeApiServer.Json(200,speechJob);
		}

		///<summary>SCRIBE-3: as routes/speech/drafts.rs answers, in its order.</summary>
		private (int,string,string,string,bool,bool) Draft(RecordedRequest recordedRequest,SpeechJob speechJob) {
			ListDraftBodies.Add(recordedRequest.Body);
			SpeechDraftRequest speechDraftRequest=JsonSerializer.Deserialize<SpeechDraftRequest>(recordedRequest.Body,ApiJson.Options)!;
			List<SpeechDraftContextTemplatePromptsItem> listPrompts=speechDraftRequest.Context?.TemplatePrompts??new List<SpeechDraftContextTemplatePromptsItem>();
			if(listPrompts.Any(x => string.IsNullOrWhiteSpace(x.Name) || (x.Options??new List<string>()).Any(string.IsNullOrWhiteSpace))) {
				return Problem(400,"invalid","Text is missing.","Context.TemplatePrompts");
			}
			if(listPrompts.Count>100 || listPrompts.Any(x => x.Name.Length>255 || x.Options?.Count>100 || x.Options?.Any(y => y.Length>255)==true)) {
				return Problem(422,"context_too_large","The lists sent are larger than drafts take");
			}
			if(speechDraftRequest.Context?.Aftercare!=null && (!HasAftercare || speechDraftRequest.Context.DocumentType!="PatientSummary")) {
				return Problem(400,"unknown","not a list drafts choose from","Context.Aftercare");
			}
			SpeechDraftContext context=speechDraftRequest.Context??new SpeechDraftContext();
			if(listPrompts.Any(x => x.Several!=null) && (!HasTemplateAnswers || listPrompts.Any(x => x.Several==true && !(x.Options?.Count>0)))) {
				return Problem(400,"invalid","Several","Context.TemplatePrompts");
			}
			if(context.Placeholders!=null && (!HasPlaceholderKinds || (context.Placeholders!="Kinds" && context.Placeholders!="Patient"))) {
				return Problem(400,"unknown","not a list drafts choose from","Context.Placeholders");
			}
			if((context.Change!=null || context.Previous!=null) && (!HasDocumentChange || speechDraftRequest.Kind!="Document")) {
				return Problem(400,"not_allowed","only a document draft is changed","Context.Change");
			}
			if(context.Change?.Length>500 || context.Previous?.Length>20000) {
				return Problem(422,"context_too_large","The lists sent are larger than drafts take");
			}
			if(speechDraftRequest.Kind=="Document" && speechDraftRequest.Context?.DocumentType==null) {
				return Problem(400,"required","the kind of document","Context.DocumentType");
			}
			if(speechJob.State!="Ready") {
				return Problem(409,"wrong_state","Only a job ready for review takes a draft");
			}
			if(speechDraftRequest.Kind=="Summary" ? speechJob.Kind!="Note" && speechJob.Kind!="Template" && speechJob.Kind!="Ambient"
				: speechDraftRequest.Kind=="AmbientNote" ? speechJob.Kind!="Ambient" : speechDraftRequest.Kind!=speechJob.Kind
				&& !(HasTemplateAnswers && speechDraftRequest.Kind=="Template" && speechJob.Kind=="Note"))
			{
				return Problem(409,"no_draft_for_kind","This job does not take a draft of this kind");
			}
			if(speechDraftRequest.Kind=="Template" && listPrompts.Count==0) {
				return Problem(400,"required","The template's prompts","Context.TemplatePrompts");
			}
			if(!AreDraftsOn) {
				return Problem(409,"drafts_off","Drafts are turned off for this practice");
			}
			if(DraftRefusal.code!="") {
				return Problem(DraftRefusal.status,DraftRefusal.code,"The API's words for "+DraftRefusal.code);
			}
			SpeechDraft speechDraft=new SpeechDraft { Kind=speechDraftRequest.Kind,Model="example-model",Redactions=2,DateTimeCreated=DateTimeOffset.UtcNow,
				Content=JsonSerializer.SerializeToElement(FuncDraft(speechDraftRequest,speechJob.Transcript??"")) };
			speechJob.Drafts=(speechJob.Drafts??new List<SpeechDraft>()).Where(x => x.Kind!=speechDraft.Kind).Append(speechDraft).ToList();
			return FakeApiServer.Json(201,speechDraft);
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
			if(speechJobCreate.Kind=="Document") {
				if(speechJobCreate.AudioFileName!=null || string.IsNullOrWhiteSpace(speechJobCreate.SourceText) || speechJobCreate.SourceText.Length>100000 || speechJobCreate.PatNum<1) {
					return Problem(400,"invalid","The request is not valid.");
				}
				SpeechJob speechJobDocument=Add(userNum,"Ready",x => {
					x.Kind=speechJobCreate.Kind;
					x.PatNum=speechJobCreate.PatNum;
					x.AptNum=speechJobCreate.AptNum;
					x.Place=speechJobCreate.Place;
					x.AudioFileName=null;
					x.AudioSha256=null;
					x.AudioSeconds=null;
					x.Transcript=speechJobCreate.SourceText;
				});
				_dictKeys[key]=(recordedRequest.Body,speechJobDocument.JobNum);
				return Lose(FakeApiServer.Json(201,speechJobDocument));
			}
			if(speechJobCreate.SourceText!=null) {
				return Problem(400,"not_allowed","only a Document job has source text","SourceText");
			}
			if(!DictationFolder.IsName(speechJobCreate.AudioFileName) || !DictationFolder.IsSha256(speechJobCreate.AudioSha256) || speechJobCreate.PatNum<1) {
				return Problem(400,"invalid","The request is not valid.");
			}
			if(speechJobCreate.Kind=="Ambient") {
				(int status,string code)=GetAmbientRefusal(speechJobCreate);
				if(status!=0) {
					return Problem(status,code,"The API's words for "+code);
				}
			}
			else if(speechJobCreate.AudioSeconds>1800) {
				return Problem(422,"too_long","The recording is longer than 30 minutes.");
			}
			if(ProvNumRefused>0 && speechJobCreate.ProvNum==ProvNumRefused) {
				return Problem(422,"invalid_provider","The provider is hidden.","ProvNum");
			}
			if(ListJobs.Any(x => x.AudioFileName==speechJobCreate.AudioFileName)) {
				return Problem(409,"audio_name_taken","A dictation has this recording already.");
			}
			SpeechJob speechJob=Add(userNum,"Waiting",x => {
				x.Kind=speechJobCreate.Kind;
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
			ActionJobMade();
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
				speechJobListed.Segments=null;
				speechJobListed.Drafts=null;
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
