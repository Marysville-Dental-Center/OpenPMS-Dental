// SCRIBE-1 (docs/specs/scribe-1-dictation.md, section 9): the speech part's operations through one session: the dictation jobs (listSpeechJobs,
// createSpeechJob, getSpeechJob, retrySpeechJob, acceptSpeechJob, discardSpeechJob), drafts of a job (createSpeechDraft, SCRIBE-3), the transcription
// computer (getSpeechTranscriber, getSpeechQueue), the providers' microphones and buttons (listSpeechDevices, setSpeechDevices) and live phrases
// (transcribeSpeechPhrase; SCRIBE-5b, docs/specs/scribe-structured-entry.md, section 1), and a patient's answers on recording a visit
// (listSpeechConsents, recordSpeechConsent; SCRIBE-8, read through VisitConsents). The settings are the catalog's (ApiSettingsClient, part Speech).
// Synchronous: the windows call it on a background thread. A job's transcript, prompt and drafts are answer data: nothing here logs them (ApiLog names
// operations, statuses and codes only) and no message carries them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A job's State, as the specification names them. A value this build does not know is shown as waiting.</summary>
	public static class SpeechJobStates {
		public const string Waiting="Waiting";
		public const string Transcribing="Transcribing";
		public const string Ready="Ready";
		public const string Failed="Failed";
		public const string Accepted="Accepted";
		public const string Discarded="Discarded";
		public const string Expired="Expired";

		///<summary>Accepted, thrown away or expired: its text is gone.</summary>
		public static bool IsClosed(string state) {
			return state==Accepted || state==Discarded || state==Expired;
		}
	}

	///<summary>The speech operations for one signed-in session. Throws ApiException.</summary>
	public sealed class SpeechClient {
		public const string ResourceJobs="/speech/jobs";
		public const string ResourceDevices="/speech/devices";
		public const string ResourceTranscriber="/speech/transcriber";
		public const string FeatureSpeakingProvider="SpeakingProvider";
		public const string FeatureTranscriberState="TranscriberState";
		///<summary>On ResourceTranscriber: the practice's own terms are answered when asked for.</summary>
		public const string FeaturePracticeTerms="PracticeTerms";
		public const string EventsJobs="speech.job.*";
		public const string EventTranscriber="speech.transcriber.changed";
		public const string EventDevices="speech.devices.updated";
		public const string EventSettings="speech.settings.updated";
		public const string CodeAudioNameTaken="audio_name_taken";
		public const string CodeIdempotencyMismatch="idempotency_mismatch";
		public const string CodeWrongState="wrong_state";
		public const string CodeDraftsOff="drafts_off";
		public const string EventConsent="speech.consent.recorded";
		public const string CodeConsentTextChanged="consent_text_changed";
		public const string KindNote="Note";
		///<summary>A note a template can be filled from too (and a summary written, as from a Note): what notes are dictated as while the practice has drafts
		///on, since which of them the user will want is not known before the text is there. With FeatureTemplateAnswers a Note does both.</summary>
		public const string KindTemplate="Template";
		///<summary>A document written from the chart's texts (SCRIBE-7): a job with no recording, Ready at once.</summary>
		public const string KindDocument="Document";
		///<summary>Of a document's place: a random number by which its job is found again when the answer to its creation was lost. It says nothing by itself.
		///</summary>
		public const string KeyDocumentId="DocumentId";
		///<summary>General aftercare in a patient's visit summary, on ResourceJobs.</summary>
		public const string FeatureAftercare="Aftercare";
		///<summary>On ResourceJobs: a template's draft answers by the places of the prompts and responses sent, a prompt may take several, and a Note is filled into a
		///template too.</summary>
		public const string FeatureTemplateAnswers="TemplateAnswers";
		///<summary>On ResourceJobs: a document's draft is asked for with what to change in the one before.</summary>
		public const string FeatureDocumentChange="DocumentChange";
		///<summary>On ResourceJobs: what was taken out is written by its kind (DraftPlaceholders).</summary>
		public const string FeaturePlaceholderKinds="PlaceholderKinds";
		///<summary>SCRIBE-2b: an exam in one recording, read by the program into the tooth chart's list.</summary>
		public const string KindConditions="Conditions";
		///<summary>SCRIBE-8: a recorded visit.</summary>
		public const string KindAmbient="Ambient";
		///<summary>The API lets the language model's provider take 2 minutes.</summary>
		public static readonly TimeSpan TimeoutDraft=TimeSpan.FromSeconds(150);
		public const int PageSize=100;
		///<summary>The most jobs read; a longer list is cut.</summary>
		public const int MaxJobs=500;
		///<summary>A 412 on the list of devices, in staff words.</summary>
		public const string MessageDevicesChanged="The providers' devices were changed on another computer. The list is read again to show the change; then "
			+"make yours again.";
		///<summary>What dictation cannot do without: the six job operations.</summary>
		public static IReadOnlyList<string> OperationIdsJobs { get; }=Array.AsReadOnly(new[] { ApiOperations.ListSpeechJobs.OperationId,
			ApiOperations.CreateSpeechJob.OperationId,ApiOperations.GetSpeechJob.OperationId,ApiOperations.RetrySpeechJob.OperationId,
			ApiOperations.AcceptSpeechJob.OperationId,ApiOperations.DiscardSpeechJob.OperationId });
		private readonly Func<ApiSession> _funcSession;

		///<summary>funcSession: ApiConnection.GetSession in the program, a test's session in the tests.</summary>
		public SpeechClient(Func<ApiSession> funcSession) {
			_funcSession=funcSession;
		}

		#region Jobs
		///<summary>The jobs the user may see (their own, those of the provider they are, and those they review), newest first, at most MaxJobs. states:
		///only these; null for the open ones (Waiting, Transcribing, Ready, Failed). No transcripts (GetJob has them). isBackground: not asked by the user.
		///</summary>
		public List<SpeechJob> ListJobs(IReadOnlyCollection<string>? states=null,bool isBackground=false) {
			List<SpeechJob> listJobs=new List<SpeechJob>();
			for(int offset=0;offset<MaxJobs;offset+=PageSize) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Limit",PageSize.ToString(CultureInfo.InvariantCulture)),
				};
				if(states!=null && states.Count>0) {
					listQuery.Add(new KeyValuePair<string,string>("State",string.Join(",",states)));
				}
				SpeechJobList speechJobList=_funcSession().Send<SpeechJobList>(
					new ApiCall(ApiOperations.ListSpeechJobs) { Query=listQuery,IsBackground=isBackground }).Value!;
				listJobs.AddRange(speechJobList.Items.Where(x => x!=null));
				if(speechJobList.Items.Count<PageSize || string.IsNullOrEmpty(speechJobList.Next)) {
					break;
				}
			}
			return listJobs.GroupBy(x => x.JobNum).Select(x => x.First()).Take(MaxJobs).ToList();
		}

		///<summary>One job with its transcript. A job the user may not see, or no longer there, is a 404.</summary>
		public SpeechJob GetJob(long jobNum,bool isBackground=false) {
			return _funcSession().Send<SpeechJob>(new ApiCall(ApiOperations.GetSpeechJob) { PathValues=Path(jobNum),IsBackground=isBackground }).Value!;
		}

		///<summary>Sends a recording already in the dictation folder, or a document's texts. idempotencyKey: one per recording, so a retry replays the first answer.</summary>
		public SpeechJob CreateJob(SpeechJobCreate speechJobCreate,string idempotencyKey) {
			return _funcSession().Send<SpeechJob>(new ApiCall(ApiOperations.CreateSpeechJob) { Body=speechJobCreate,IdempotencyKey=idempotencyKey }).Value!;
		}

		public static long MakeDocumentId() {
			return (long)(BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8))>>1)|1;//never 0, and positive
		}

		///<summary>A document's place with its number.</summary>
		public static SpeechPlace WithDocumentId(SpeechPlace speechPlace,long documentId) {
			JsonObject jsonObjectKeys=speechPlace.Keys?.ValueKind==JsonValueKind.Object ? JsonObject.Create(speechPlace.Keys.Value)! : new JsonObject();
			jsonObjectKeys[KeyDocumentId]=documentId;
			return new SpeechPlace { Window=speechPlace.Window,Field=speechPlace.Field,Keys=JsonSerializer.SerializeToElement(jsonObjectKeys) };
		}

		///<summary>0 for a job that is no document's, or of an earlier version of the program.</summary>
		public static long GetDocumentId(SpeechJob speechJob) {
			return speechJob.Kind==KindDocument && speechJob.Place?.Keys?.ValueKind==JsonValueKind.Object
				&& speechJob.Place.Keys.Value.TryGetProperty(KeyDocumentId,out JsonElement jsonElement) && jsonElement.ValueKind==JsonValueKind.Number
				&& jsonElement.TryGetInt64(out long documentId) ? documentId : 0;
		}

		///<summary>Sends a Failed job for transcription again.</summary>
		public SpeechJob RetryJob(long jobNum) {
			return _funcSession().Send<SpeechJob>(new ApiCall(ApiOperations.RetrySpeechJob) { PathValues=Path(jobNum) }).Value!;
		}

		///<summary>Closes a reviewed job whose text was saved: its text and recording are deleted. A job already closed, or gone, counts as done. draftKind:
		///the draft the saved text came from, "" for the dictated text.</summary>
		public void AcceptJob(long jobNum,string draftKind="") {
			SendClosing(new ApiCall(ApiOperations.AcceptSpeechJob) { PathValues=Path(jobNum),Body=new SpeechAccept { DraftKind=draftKind=="" ? null : draftKind } });
		}

		///<summary>Has the API make a draft of a Ready job: it sends the job's transcript and the request's lists to its language model provider, the
		///patient's identifiers taken out. Takes up to 2 minutes. DictationDraftTexts.GetProblem says a refusal in staff words. Throws
		///OperationCanceledException when cancelled; the API may then still finish it and keep it on the job.</summary>
		public SpeechDraft CreateDraft(long jobNum,DictationDraftRequest dictationDraftRequest,CancellationToken cancellationToken) {
			return CreateDraft(jobNum,dictationDraftRequest.Kind,dictationDraftRequest.Context,cancellationToken);
		}

		///<summary>As the other, for a kind and its lists.</summary>
		public SpeechDraft CreateDraft(long jobNum,string kind,SpeechDraftContext speechDraftContext,CancellationToken cancellationToken) {
			return _funcSession().Send<SpeechDraft>(new ApiCall(ApiOperations.CreateSpeechDraft) { PathValues=Path(jobNum),Timeout=TimeoutDraft,
				CancellationToken=cancellationToken,Body=new SpeechDraftRequest { Kind=kind,Context=speechDraftContext } }).Value!;
		}

		///<summary>Throws an open job away with its recording. A job already closed, or gone, counts as done.</summary>
		public void DiscardJob(long jobNum) {
			SendClosing(new ApiCall(ApiOperations.DiscardSpeechJob) { PathValues=Path(jobNum) });
		}

		private void SendClosing(ApiCall apiCall) {
			try {
				_funcSession().Send<SpeechJob>(apiCall);
			}
			catch(ApiException ex) when(ex.Status==404 || (ex.Status==409 && ex.Code==CodeWrongState)) {
				//Closed or deleted meanwhile (another computer, its days over, or this call's first answer lost): nothing is left to do. A job that is open
				//but not Ready cannot be accepted either; it is only accepted here after its text was read, which needs Ready.
				ApiLog.Write("Speech job "+apiCall.PathValues!["JobNum"].ToString(CultureInfo.InvariantCulture)+" was already closed ("+ex.ToLogLine()+")");
			}
		}

		private static Dictionary<string,long> Path(long jobNum) {
			return new Dictionary<string,long> { { "JobNum",jobNum } };
		}
		#endregion Jobs

		#region The transcription computer
		public SpeechTranscriber GetTranscriber(bool isBackground=false) {
			return _funcSession().Send<SpeechTranscriber>(new ApiCall(ApiOperations.GetSpeechTranscriber) { IsBackground=isBackground }).Value!;
		}

		///<summary>The abbreviations of the procedure codes completed most often, the most used first. Only with FeaturePracticeTerms; once per sign-in, as they are counted anew each time.</summary>
		public List<string> GetPracticeTerms() {
			return _funcSession().Send<SpeechTranscriber>(new ApiCall(ApiOperations.GetSpeechTranscriber) {
				Query=new List<KeyValuePair<string,string>> { KeyValuePair.Create(FeaturePracticeTerms,"true") } }).Value!.PracticeTerms??new List<string>();
		}

		///<summary>The counts of the queue (Items and AudioToDelete are empty for staff).</summary>
		public SpeechQueue GetQueue(bool isBackground=false) {
			return _funcSession().Send<SpeechQueue>(new ApiCall(ApiOperations.GetSpeechQueue) { IsBackground=isBackground }).Value!;
		}
		#endregion The transcription computer

		#region A patient's answers on recording a visit
		///<summary>What recording a visit needs besides dictation's operations.</summary>
		public static IReadOnlyList<string> OperationIdsVisits { get; }=Array.AsReadOnly(new[] { ApiOperations.ListSpeechConsents.OperationId,
			ApiOperations.RecordSpeechConsent.OperationId,ApiOperations.CreateSpeechDraft.OperationId });

		///<summary>The patient's last answers, the newest first; not checked (VisitConsents does).</summary>
		public List<SpeechConsent> ListConsents(long patNum,bool isBackground=false) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
				new KeyValuePair<string,string>("PatNum",patNum.ToString(CultureInfo.InvariantCulture)),
				new KeyValuePair<string,string>("Limit","20"),
			};
			return _funcSession().Send<SpeechConsentList>(new ApiCall(ApiOperations.ListSpeechConsents) { Query=listQuery,IsBackground=isBackground }).Value!.Items;
		}

		///<summary>Records what the patient answered to the text of this version, under the signed-in user. 409 CodeConsentTextChanged: the text was changed
		///since, so nothing is recorded and the new one is shown.</summary>
		public SpeechConsent RecordConsent(long patNum,bool isAgreed,int consentTextVersion) {
			return Rows.KeptCreates.Send<SpeechConsent>(_funcSession(),new object(),new ApiCall(ApiOperations.RecordSpeechConsent) {
				Body=new SpeechConsentCreate { PatNum=patNum,Agreed=isAgreed,ConsentTextVersion=consentTextVersion } }).Value!;
		}
		#endregion A patient's answers on recording a visit

		#region Live phrases
		///<summary>A little longer than PhraseQueue waits, which gives up first and cancels the call.</summary>
		public static readonly TimeSpan TimeoutPhrase=TimeSpan.FromSeconds(12);
		///<summary>What the API takes as a phrase's prompt.</summary>
		public const int MaxPhrasePrompt=1000;
		///<summary>A text longer than this is no phrase of a few seconds; it is not read.</summary>
		private const int MaxPhraseText=2000;

		///<summary>Transcribes one live phrase and waits for its text, on a background thread. The sound goes from memory into the request and nowhere else.
		///It is sent once, never tried again: what was said after it may already be read. Every answer is one: the text, or why there is none
		///(PhraseAnswer.FromErrorCode: 503 transcriber_offline and transcriber_paused end the mode, anything else is this phrase lost). prompt: the mode's
		///words, never anything of the patient's. Throws OperationCanceledException when the caller cancels, and nothing else of the API's.</summary>
		public PhraseAnswer TranscribePhrase(SpokenPhrase spokenPhrase,string prompt,CancellationToken cancellationToken) {
			SpeechPhrase speechPhrase=new SpeechPhrase { Audio=Convert.ToBase64String(GetWav(spokenPhrase.Samples)),
				Prompt=prompt=="" ? null : prompt.Substring(0,Math.Min(prompt.Length,MaxPhrasePrompt)) };
			try {
				SpeechPhraseText speechPhraseText=_funcSession().Send<SpeechPhraseText>(new ApiCall(ApiOperations.TranscribeSpeechPhrase) {
					Body=speechPhrase,IsRetryAllowed=false,Timeout=TimeoutPhrase,CancellationToken=cancellationToken }).Value!;
				string text=speechPhraseText.Text??"";
				return text.Length>MaxPhraseText ? PhraseAnswer.FromErrorCode(null) : PhraseAnswer.FromText(text);
			}
			catch(ApiException ex) {//logged by the transport, with its operation, status and code
				return PhraseAnswer.FromErrorCode(ex.Code);
			}
		}

		///<summary>The samples as the WAV file the API takes, in memory only.</summary>
		private static byte[] GetWav(short[] samples) {
			MemoryStream memoryStream=new MemoryStream(PcmWavFile.HeaderBytes+samples.Length*PcmWavFile.BytesPerSample);
			using(PcmWavFile pcmWavFile=new PcmWavFile(memoryStream)) {//disposes the stream, whose bytes ToArray still gives
				pcmWavFile.Write(samples);
				pcmWavFile.Close();
			}
			return memoryStream.ToArray();
		}
		#endregion Live phrases

		#region Providers' devices
		///<summary>Every device the practice has assigned, with the list's ETag for SetDevices.</summary>
		public List<SpeechDevice> ListDevices(out string eTag,bool isBackground=false) {
			ApiResponse<SpeechDeviceList> apiResponse=_funcSession().Send<SpeechDeviceList>(
				new ApiCall(ApiOperations.ListSpeechDevices) { IsBackground=isBackground });
			eTag=apiResponse.ETag;
			return apiResponse.Value!.Items.Where(x => x!=null).ToList();
		}

		///<summary>Replaces the whole list with eTag as read (a 412 says MessageDevicesChanged). Returns it as saved, with its new ETag. Throws
		///ArgumentException when the list does not pass DictationDevices.GetListProblem.</summary>
		public List<SpeechDevice> SetDevices(List<SpeechDevice> listDevices,string eTag,out string eTagNew) {
			string problem=DictationDevices.GetListProblem(listDevices);
			if(problem!="") {
				throw new ArgumentException(problem,nameof(listDevices));
			}
			if(string.IsNullOrEmpty(eTag)) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.SetSpeechDevices.OperationId,"not_read","",MessageDevicesChanged);
			}
			try {
				ApiResponse<SpeechDeviceList> apiResponse=_funcSession().Send<SpeechDeviceList>(new ApiCall(ApiOperations.SetSpeechDevices) {
					Body=new SpeechDevicesUpdate { Items=listDevices },IfMatch=eTag });
				eTagNew=apiResponse.ETag;
				return apiResponse.Value!.Items.Where(x => x!=null).ToList();
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,MessageDevicesChanged);
			}
		}
		#endregion Providers' devices
	}
}
